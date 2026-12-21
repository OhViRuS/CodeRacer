import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
    fetchCurrentUser,
    fetchPasswordResetAvailability,
    loginUser,
    registerUser,
    requestPasswordReset,
    resetPassword
} from './authApi';
import { NETWORK_ERROR_MESSAGE } from './apiErrors';
import { jsonResponse } from '../test/http';

describe('authApi', () => {
    const fetchMock = vi.fn();

    beforeEach(() => {
        fetchMock.mockReset();
        vi.stubGlobal('fetch', fetchMock);
    });

    afterEach(() => {
        vi.unstubAllGlobals();
    });

    describe('registerUser', () => {
        it('posts the registration form as JSON and returns the response', async () => {
            const auth = { token: 'jwt', user: { id: 'u1', userName: 'ana' } };
            fetchMock.mockResolvedValue(jsonResponse(auth));

            const result = await registerUser('ana', 'ana@example.com', 'Secret123!', 'Secret123!');

            expect(result).toEqual(auth);
            const [url, options] = fetchMock.mock.calls[0];
            expect(url).toBe('/api/users/register');
            expect(options.method).toBe('POST');
            expect(options.headers['Content-Type']).toBe('application/json');
            expect(JSON.parse(options.body)).toEqual({
                userName: 'ana',
                email: 'ana@example.com',
                password: 'Secret123!',
                confirmPassword: 'Secret123!'
            });
        });

        it('throws the server message when registration is rejected', async () => {
            fetchMock.mockResolvedValue(
                jsonResponse({ message: 'User name is already taken' }, { status: 409 })
            );

            await expect(registerUser('ana', 'a@b.c', 'x', 'x')).rejects.toMatchObject({
                message: 'User name is already taken',
                status: 409
            });
        });

        it('throws the network message when the server cannot be reached', async () => {
            fetchMock.mockRejectedValue(new TypeError('Failed to fetch'));

            await expect(registerUser('ana', 'a@b.c', 'x', 'x')).rejects.toThrow(
                NETWORK_ERROR_MESSAGE
            );
        });
    });

    describe('loginUser', () => {
        it('posts the user name or email with the password', async () => {
            fetchMock.mockResolvedValue(jsonResponse({ token: 'jwt' }));

            await loginUser('ana@example.com', 'Secret123!');

            const [url, options] = fetchMock.mock.calls[0];
            expect(url).toBe('/api/users/login');
            expect(options.method).toBe('POST');
            expect(JSON.parse(options.body)).toEqual({
                userNameOrEmail: 'ana@example.com',
                password: 'Secret123!'
            });
        });

        it('uses the fallback message when the response has no details', async () => {
            fetchMock.mockResolvedValue(jsonResponse({}, { status: 401 }));

            await expect(loginUser('ana', 'wrong')).rejects.toMatchObject({
                message: 'Login failed',
                status: 401
            });
        });

        it('throws the network message when the server cannot be reached', async () => {
            fetchMock.mockRejectedValue(new TypeError('Failed to fetch'));

            await expect(loginUser('ana', 'x')).rejects.toThrow(NETWORK_ERROR_MESSAGE);
        });
    });

    describe('fetchCurrentUser', () => {
        it('sends the token as a bearer header', async () => {
            const user = { id: 'u1', userName: 'ana' };
            fetchMock.mockResolvedValue(jsonResponse(user));

            const result = await fetchCurrentUser('jwt');

            expect(result).toEqual(user);
            expect(fetchMock).toHaveBeenCalledWith('/api/users/me', {
                headers: { Authorization: 'Bearer jwt' }
            });
        });

        it('keeps the 401 status so the caller can end the session', async () => {
            fetchMock.mockResolvedValue(jsonResponse({}, { status: 401 }));

            await expect(fetchCurrentUser('expired')).rejects.toMatchObject({
                message: 'Failed to load current user',
                status: 401
            });
        });

        it('throws the network message when the server cannot be reached', async () => {
            fetchMock.mockRejectedValue(new TypeError('Failed to fetch'));

            await expect(fetchCurrentUser('jwt')).rejects.toThrow(NETWORK_ERROR_MESSAGE);
        });
    });

    describe('fetchPasswordResetAvailability', () => {
        it('returns what the server says', async () => {
            fetchMock.mockResolvedValue(jsonResponse({ available: true }));

            await expect(fetchPasswordResetAvailability()).resolves.toBe(true);
            expect(fetchMock).toHaveBeenCalledWith('/api/users/forgot-password/available');
        });

        it('returns false when the server says no', async () => {
            fetchMock.mockResolvedValue(jsonResponse({ available: false }));

            await expect(fetchPasswordResetAvailability()).resolves.toBe(false);
        });

        // A failed check must not look like a "no", so the caller can try again.
        it('throws when the server answers with an error', async () => {
            fetchMock.mockResolvedValue(jsonResponse({}, { status: 500 }));

            await expect(fetchPasswordResetAvailability()).rejects.toThrow();
        });

        it('throws the network message when the server cannot be reached', async () => {
            fetchMock.mockRejectedValue(new TypeError('Failed to fetch'));

            await expect(fetchPasswordResetAvailability()).rejects.toThrow(NETWORK_ERROR_MESSAGE);
        });
    });

    describe('requestPasswordReset', () => {
        it('posts the email and returns the message from the server', async () => {
            fetchMock.mockResolvedValue(
                jsonResponse({ message: 'If an account exists...' }, { status: 202 })
            );

            const message = await requestPasswordReset('ana@example.com');

            expect(message).toBe('If an account exists...');
            const [url, options] = fetchMock.mock.calls[0];
            expect(url).toBe('/api/users/forgot-password');
            expect(options.method).toBe('POST');
            expect(JSON.parse(options.body)).toEqual({ email: 'ana@example.com' });
        });

        it('throws the field error when the text is not an email address', async () => {
            fetchMock.mockResolvedValue(
                jsonResponse(
                    { errors: { Email: ['The Email field is not a valid e-mail address.'] } },
                    { status: 400 }
                )
            );

            await expect(requestPasswordReset('nope')).rejects.toThrow(
                'The Email field is not a valid e-mail address.'
            );
        });

        it('keeps the 429 status when too many requests were made', async () => {
            fetchMock.mockResolvedValue(jsonResponse({}, { status: 429 }));

            await expect(requestPasswordReset('ana@example.com')).rejects.toMatchObject({
                message: 'Could not request a password reset',
                status: 429
            });
        });

        it('throws the network message when the server cannot be reached', async () => {
            fetchMock.mockRejectedValue(new TypeError('Failed to fetch'));

            await expect(requestPasswordReset('ana@example.com')).rejects.toThrow(
                NETWORK_ERROR_MESSAGE
            );
        });
    });

    describe('resetPassword', () => {
        it('posts the token and both password fields, and expects no body back', async () => {
            fetchMock.mockResolvedValue({ ok: true, status: 204 });

            await expect(
                resetPassword('tok', 'NewPassword1', 'NewPassword1')
            ).resolves.toBeUndefined();

            const [url, options] = fetchMock.mock.calls[0];
            expect(url).toBe('/api/users/reset-password');
            expect(options.method).toBe('POST');
            expect(JSON.parse(options.body)).toEqual({
                token: 'tok',
                newPassword: 'NewPassword1',
                confirmPassword: 'NewPassword1'
            });
        });

        it('throws the server message for an invalid or expired link', async () => {
            fetchMock.mockResolvedValue(
                jsonResponse(
                    { message: 'This password reset link is invalid or has expired.' },
                    { status: 400 }
                )
            );

            await expect(
                resetPassword('old', 'NewPassword1', 'NewPassword1')
            ).rejects.toMatchObject({
                message: 'This password reset link is invalid or has expired.',
                status: 400
            });
        });

        it('throws the network message when the server cannot be reached', async () => {
            fetchMock.mockRejectedValue(new TypeError('Failed to fetch'));

            await expect(resetPassword('tok', 'NewPassword1', 'NewPassword1')).rejects.toThrow(
                NETWORK_ERROR_MESSAGE
            );
        });
    });
});
