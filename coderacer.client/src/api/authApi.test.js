import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fetchCurrentUser, loginUser, registerUser } from './authApi';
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
});
