
using System.IO.Ports;

namespace Sprouty.Api.Services;

public interface ISerialConnectionService
{
    bool IsOpen { get; }

    void Open();
    string ReadLine();
    void WriteLine(string command);
    void Close();

    Task<string> SendCommandAndWaitForResponseAsync(
        string command,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    bool TryHandleIncomingLine(string line);
}

public sealed class SerialConnectionService : ISerialConnectionService, IDisposable
{
    private readonly IConfiguration _configuration;
    private readonly object _stateLock = new();
    private readonly object _writeLock = new();
    private readonly object _responseLock = new();
    private readonly SemaphoreSlim _commandSemaphore = new(1, 1);

    private SerialPort? _serialPort;
    private TaskCompletionSource<string>? _pendingResponse;

    public SerialConnectionService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public bool IsOpen
    {
        get
        {
            lock (_stateLock)
                return _serialPort?.IsOpen == true;
        }
    }

    public void Open()
    {
        lock (_stateLock)
        {
            if (_serialPort?.IsOpen == true)
                return;

            string portName =
                _configuration["SerialPort:PortName"] ?? "COM3";

            int baudRate = _configuration.GetValue<int>(
                "SerialPort:BaudRate", 115200);

            int readTimeout = _configuration.GetValue<int>(
                "SerialPort:ReadTimeoutMs", 5000);

            int writeTimeout = _configuration.GetValue<int>(
                "SerialPort:WriteTimeoutMs", 2000);

            var port = new SerialPort(portName, baudRate)
            {
                NewLine = "\n",
                ReadTimeout = readTimeout,
                WriteTimeout = writeTimeout
            };

            try
            {
                port.Open();
                _serialPort = port;
            }
            catch
            {
                port.Dispose();
                throw;
            }
        }
    }

    public string ReadLine()
    {
        SerialPort port;

        lock (_stateLock)
        {
            port = _serialPort
                ?? throw new InvalidOperationException(
                    "Serial port is not initialized.");

            if (!port.IsOpen)
                throw new InvalidOperationException(
                    "Serial port is not open.");
        }

        return port.ReadLine();
    }

    public void WriteLine(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
            throw new ArgumentException(
                "Serial command cannot be empty.", nameof(command));

        lock (_writeLock)
        {
            SerialPort port;

            lock (_stateLock)
            {
                port = _serialPort
                    ?? throw new InvalidOperationException(
                        "Serial port is not initialized.");

                if (!port.IsOpen)
                    throw new InvalidOperationException(
                        "Serial port is not open.");
            }

            port.WriteLine(command);
        }
    }

    public async Task<string> SendCommandAndWaitForResponseAsync(
        string command,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        await _commandSemaphore.WaitAsync(cancellationToken);

        TaskCompletionSource<string>? responseSource = null;

        try
        {
            if (!IsOpen)
                throw new InvalidOperationException(
                    "Serial port is not open.");

            responseSource = new TaskCompletionSource<string>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            lock (_responseLock)
            {
                _pendingResponse = responseSource;
            }

            WriteLine(command);

            return await responseSource.Task.WaitAsync(
                timeout, cancellationToken);
        }
        finally
        {
            lock (_responseLock)
            {
                if (ReferenceEquals(_pendingResponse, responseSource))
                    _pendingResponse = null;
            }

            _commandSemaphore.Release();
        }
    }

    public bool TryHandleIncomingLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return false;

        string trimmed = line.Trim();

        bool isResponse =
            trimmed.StartsWith("DEVICE_CODE_SET_OK:", StringComparison.Ordinal) ||
            trimmed.StartsWith("DEVICE_CODE_SET_ERROR:", StringComparison.Ordinal);

        if (!isResponse)
            return false;

        TaskCompletionSource<string>? responseSource;

        lock (_responseLock)
        {
            responseSource = _pendingResponse;
        }

        responseSource?.TrySetResult(trimmed);

        return true;
    }

    public void Close()
    {
        lock (_stateLock)
        {
            if (_serialPort is null)
                return;

            try
            {
                if (_serialPort.IsOpen)
                    _serialPort.Close();
            }
            finally
            {
                _serialPort.Dispose();
                _serialPort = null;
            }
        }
    }

    public void Dispose()
    {
        Close();
        _commandSemaphore.Dispose();
    }
}

