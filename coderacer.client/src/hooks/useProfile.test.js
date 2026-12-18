import { renderHook, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import useProfile from './useProfile';
import { fetchMyProfile, fetchPublicProfile } from '../api/profileApi';

vi.mock('../api/profileApi', () => ({
    fetchMyProfile: vi.fn(),
    fetchPublicProfile: vi.fn()
}));

function httpError(status, message = `HTTP ${status}`) {
    const error = new Error(message);
    error.status = status;
    return error;
}

describe('useProfile', () => {
    beforeEach(() => {
        fetchMyProfile.mockReset();
        fetchPublicProfile.mockReset();
    });

    it('loads the profile for the token', async () => {
        const profile = { user: { userName: 'ana' } };
        fetchMyProfile.mockResolvedValue(profile);

        const { result } = renderHook(() =>
            useProfile('jwt', { onSessionExpired: vi.fn(), onClose: vi.fn() })
        );

        await waitFor(() => expect(result.current.profile).toBe(profile));
        expect(fetchMyProfile).toHaveBeenCalledWith('jwt');
        expect(result.current.error).toBeNull();
    });

    it('closes right away without a token', () => {
        const onClose = vi.fn();

        renderHook(() => useProfile(null, { onSessionExpired: vi.fn(), onClose }));

        expect(onClose).toHaveBeenCalledTimes(1);
        expect(fetchMyProfile).not.toHaveBeenCalled();
    });

    it('ends the session and closes on a 401', async () => {
        fetchMyProfile.mockRejectedValue(httpError(401));
        const onSessionExpired = vi.fn();
        const onClose = vi.fn();

        const { result } = renderHook(() => useProfile('expired', { onSessionExpired, onClose }));

        await waitFor(() => expect(onClose).toHaveBeenCalledTimes(1));
        expect(onSessionExpired).toHaveBeenCalledTimes(1);
        expect(result.current.error).toBeNull();
    });

    it('returns other errors to show', async () => {
        fetchMyProfile.mockRejectedValue(httpError(500, 'Server error, try again later'));
        const onClose = vi.fn();

        const { result } = renderHook(() =>
            useProfile('jwt', { onSessionExpired: vi.fn(), onClose })
        );

        await waitFor(() => expect(result.current.error).toBe('Server error, try again later'));
        expect(onClose).not.toHaveBeenCalled();
    });

    it('does not load again when the parent passes new callbacks', async () => {
        fetchMyProfile.mockResolvedValue({ user: { userName: 'ana' } });

        const { rerender } = renderHook(({ callbacks }) => useProfile('jwt', callbacks), {
            initialProps: { callbacks: { onSessionExpired: vi.fn(), onClose: vi.fn() } }
        });
        await waitFor(() => expect(fetchMyProfile).toHaveBeenCalledTimes(1));

        rerender({ callbacks: { onSessionExpired: vi.fn(), onClose: vi.fn() } });

        expect(fetchMyProfile).toHaveBeenCalledTimes(1);
    });

    it('clears an earlier error once a later load succeeds', async () => {
        const profile = { user: { userName: 'ana' } };
        fetchMyProfile
            .mockRejectedValueOnce(httpError(500, 'Server error, try again later'))
            .mockResolvedValueOnce(profile);
        const callbacks = { onSessionExpired: vi.fn(), onClose: vi.fn() };

        const { result, rerender } = renderHook(({ token }) => useProfile(token, callbacks), {
            initialProps: { token: 'old-jwt' }
        });
        await waitFor(() => expect(result.current.error).not.toBeNull());

        rerender({ token: 'new-jwt' });

        await waitFor(() => expect(result.current.profile).toBe(profile));
        expect(result.current.error).toBeNull();
    });

    it('loads a public player profile when userId is provided without requiring a token', async () => {
        const profile = { user: { id: 'u2', userName: 'ben' } };
        fetchPublicProfile.mockResolvedValue(profile);
        const onClose = vi.fn();

        const { result } = renderHook(() => useProfile(null, { userId: 'u2', onClose }));

        await waitFor(() => expect(result.current.profile).toBe(profile));
        expect(fetchPublicProfile).toHaveBeenCalledWith('u2');
        expect(fetchMyProfile).not.toHaveBeenCalled();
        expect(onClose).not.toHaveBeenCalled();
    });

    it('surfaces an error without expiring the session when a public profile fails to load', async () => {
        fetchPublicProfile.mockRejectedValue(httpError(404, 'Failed to load player profile'));
        const onSessionExpired = vi.fn();
        const onClose = vi.fn();

        const { result } = renderHook(() =>
            useProfile('jwt', { userId: 'missing', onSessionExpired, onClose })
        );

        await waitFor(() => expect(result.current.error).toBe('Failed to load player profile'));
        expect(onSessionExpired).not.toHaveBeenCalled();
        expect(onClose).not.toHaveBeenCalled();
    });
});
