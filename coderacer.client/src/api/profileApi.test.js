import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fetchMyProfile, fetchPublicProfile, searchPublicProfiles } from './profileApi';
import { NETWORK_ERROR_MESSAGE } from './apiErrors';
import { jsonResponse } from '../test/http';

describe('profileApi', () => {
    const fetchMock = vi.fn();

    beforeEach(() => {
        fetchMock.mockReset();
        vi.stubGlobal('fetch', fetchMock);
    });

    afterEach(() => {
        vi.unstubAllGlobals();
    });

    it('loads the signed-in player profile with the bearer token', async () => {
        const profile = { skillLevel: 'Getting started' };
        fetchMock.mockResolvedValue(jsonResponse(profile));

        await expect(fetchMyProfile('jwt')).resolves.toEqual(profile);
        expect(fetchMock).toHaveBeenCalledWith('/api/users/me/profile', {
            headers: { Authorization: 'Bearer jwt' }
        });
    });

    it('keeps the 401 status for an expired session', async () => {
        fetchMock.mockResolvedValue(jsonResponse({}, { status: 401 }));

        await expect(fetchMyProfile('expired')).rejects.toMatchObject({
            message: 'Failed to load profile',
            status: 401
        });
    });

    it('throws the network message when the server cannot be reached', async () => {
        fetchMock.mockRejectedValue(new TypeError('Failed to fetch'));

        await expect(fetchMyProfile('jwt')).rejects.toThrow(NETWORK_ERROR_MESSAGE);
    });

    it('loads a public player profile by user ID without auth', async () => {
        const profile = { user: { id: 'u-2', userName: 'ben' }, skillLevel: 'Intermediate' };
        fetchMock.mockResolvedValue(jsonResponse(profile));

        await expect(fetchPublicProfile('u-2')).resolves.toEqual(profile);
        expect(fetchMock).toHaveBeenCalledWith('/api/users/u-2/profile');
    });

    it('returns an empty list for a blank player search without calling fetch', async () => {
        await expect(searchPublicProfiles('   ')).resolves.toEqual([]);
        expect(fetchMock).not.toHaveBeenCalled();
    });

    it('searches players by query and limit', async () => {
        const matches = [{ id: 'u-2', userName: 'ben' }];
        fetchMock.mockResolvedValue(jsonResponse(matches));

        await expect(searchPublicProfiles(' ben ', 5)).resolves.toEqual(matches);
        expect(fetchMock).toHaveBeenCalledWith('/api/users/search?query=ben&limit=5');
    });
});
