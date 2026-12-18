import { act, renderHook, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { useAuth } from './useAuth';
import { fetchCurrentUser, loginUser, registerUser } from '../api/authApi';
import { STORAGE_KEYS } from '../utils/storage';

vi.mock('../api/authApi', () => ({
    fetchCurrentUser: vi.fn(),
    loginUser: vi.fn(),
    registerUser: vi.fn()
}));

function httpError(status) {
    const error = new Error(`HTTP ${status}`);
    error.status = status;
    return error;
}

const user = { id: 'u1', userName: 'ana' };

describe('useAuth', () => {
    beforeEach(() => {
        localStorage.clear();
        fetchCurrentUser.mockReset();
        loginUser.mockReset();
        registerUser.mockReset();
    });

    it('starts signed out when no token is stored', () => {
        const { result } = renderHook(() => useAuth());

        expect(result.current.token).toBeNull();
        expect(result.current.user).toBeNull();
        expect(result.current.isSessionLoading).toBe(false);
        expect(fetchCurrentUser).not.toHaveBeenCalled();
    });

    it('restores the session from a stored token', async () => {
        localStorage.setItem(STORAGE_KEYS.AUTH_TOKEN, 'stored-jwt');
        fetchCurrentUser.mockResolvedValue(user);

        const { result } = renderHook(() => useAuth());

        expect(result.current.isSessionLoading).toBe(true);
        await waitFor(() => expect(result.current.isSessionLoading).toBe(false));

        expect(fetchCurrentUser).toHaveBeenCalledWith('stored-jwt');
        expect(result.current.token).toBe('stored-jwt');
        expect(result.current.user).toEqual(user);
    });

    it.each([401, 404])('drops a stored token the server rejects with %i', async status => {
        localStorage.setItem(STORAGE_KEYS.AUTH_TOKEN, 'stale-jwt');
        fetchCurrentUser.mockRejectedValue(httpError(status));

        const { result } = renderHook(() => useAuth());

        await waitFor(() => expect(result.current.isSessionLoading).toBe(false));
        expect(result.current.token).toBeNull();
        expect(result.current.user).toBeNull();
        expect(localStorage.getItem(STORAGE_KEYS.AUTH_TOKEN)).toBeNull();
    });

    it('keeps the token when the server is only temporarily unreachable', async () => {
        localStorage.setItem(STORAGE_KEYS.AUTH_TOKEN, 'stored-jwt');
        fetchCurrentUser.mockRejectedValue(new Error('Unable to reach server'));

        const { result } = renderHook(() => useAuth());

        await waitFor(() => expect(result.current.isSessionLoading).toBe(false));
        expect(result.current.token).toBe('stored-jwt');
        expect(localStorage.getItem(STORAGE_KEYS.AUTH_TOKEN)).toBe('stored-jwt');
    });

    it('stores the token and user after logging in', async () => {
        loginUser.mockResolvedValue({ token: 'new-jwt', user });

        const { result } = renderHook(() => useAuth());

        let returnedUser;
        await act(async () => {
            returnedUser = await result.current.login('ana', 'Secret123!');
        });

        expect(loginUser).toHaveBeenCalledWith('ana', 'Secret123!');
        expect(returnedUser).toEqual(user);
        expect(result.current.token).toBe('new-jwt');
        expect(result.current.user).toEqual(user);
        expect(result.current.isAuthenticating).toBe(false);
        expect(localStorage.getItem(STORAGE_KEYS.AUTH_TOKEN)).toBe('new-jwt');
    });

    it('shows that it is authenticating while the login request runs', async () => {
        let resolveLogin;
        loginUser.mockImplementation(
            () =>
                new Promise(resolve => {
                    resolveLogin = resolve;
                })
        );

        const { result } = renderHook(() => useAuth());

        let loginPromise;
        act(() => {
            loginPromise = result.current.login('ana', 'Secret123!');
        });
        expect(result.current.isAuthenticating).toBe(true);

        await act(async () => {
            resolveLogin({ token: 'jwt', user });
            await loginPromise;
        });
        expect(result.current.isAuthenticating).toBe(false);
    });

    it('passes a failed login on to the form and stays signed out', async () => {
        loginUser.mockRejectedValue(new Error('Invalid credentials'));

        const { result } = renderHook(() => useAuth());

        await act(async () => {
            await expect(result.current.login('ana', 'wrong')).rejects.toThrow(
                'Invalid credentials'
            );
        });

        expect(result.current.token).toBeNull();
        expect(result.current.isAuthenticating).toBe(false);
        expect(localStorage.getItem(STORAGE_KEYS.AUTH_TOKEN)).toBeNull();
    });

    it('signs in right after registering', async () => {
        registerUser.mockResolvedValue({ token: 'reg-jwt', user });

        const { result } = renderHook(() => useAuth());

        await act(async () => {
            await result.current.register('ana', 'ana@example.com', 'Secret123!', 'Secret123!');
        });

        expect(registerUser).toHaveBeenCalledWith(
            'ana',
            'ana@example.com',
            'Secret123!',
            'Secret123!'
        );
        expect(result.current.token).toBe('reg-jwt');
        expect(result.current.user).toEqual(user);
        expect(localStorage.getItem(STORAGE_KEYS.AUTH_TOKEN)).toBe('reg-jwt');
    });

    it('clears the token and user on logout', async () => {
        loginUser.mockResolvedValue({ token: 'jwt', user });
        const { result } = renderHook(() => useAuth());

        await act(async () => {
            await result.current.login('ana', 'Secret123!');
        });
        act(() => {
            result.current.logout();
        });

        expect(result.current.token).toBeNull();
        expect(result.current.user).toBeNull();
        expect(localStorage.getItem(STORAGE_KEYS.AUTH_TOKEN)).toBeNull();
    });
});
