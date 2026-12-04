using System;

namespace Sprouty.Application.Exceptions
{
    // The device sent no X-Device-Code header, or a code that does not match the sensor.
    // ExceptionHandlingMiddleware turns it into 401.
    public class DeviceUnauthorizedException : Exception
    {
        public DeviceUnauthorizedException(string message = "Invalid or missing device code.") : base(message)
        {
        }
    }
}
