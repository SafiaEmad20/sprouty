import { HttpErrorResponse } from '@angular/common/http';
import { apiErrorMessage, isServerUnreachable } from './api-error';

const err = (status: number, error: unknown) => new HttpErrorResponse({ status, error });

describe('apiErrorMessage', () => {
  it('says the server is unreachable when there is no connection', () =>
    expect(apiErrorMessage(err(0, null))).toContain("Can't reach the server"));
  it('says the server is unreachable when the dev proxy cannot reach the backend', () =>
    expect(isServerUnreachable(err(500, 'Error occurred while trying to proxy: localhost:4200/api/auth/login'))).toBeTrue());
  it('shows the API message for a real API error', () => {
    expect(isServerUnreachable(err(500, { title: 'Server Error', detail: 'An unexpected error occurred.' }))).toBeFalse();
    expect(apiErrorMessage(err(401, { detail: 'Invalid email or password.' }))).toBe('Invalid email or password.');
  });
  it('shows the first validation message', () =>
    expect(apiErrorMessage(err(400, { errors: { Humidity: ['Humidity is required.'] } }))).toBe('Humidity is required.'));
  it('shows the message of the devices endpoint ({ success, message })', () =>
    expect(apiErrorMessage(err(400, { success: false, message: 'ESP32 is not connected to the backend.' }), 'x'))
      .toBe('ESP32 is not connected to the backend.'));
  it('does not treat a JSON { message } 500 as "server unreachable"', () =>
    expect(apiErrorMessage(err(500, { success: false, message: 'Timed out waiting for the device.' }), 'x'))
      .toBe('Timed out waiting for the device.'));
});
