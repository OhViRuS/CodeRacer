import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fetchRecommendations } from './recommendationsApi';
import { NETWORK_ERROR_MESSAGE } from './apiErrors';

describe('fetchRecommendations', () => {
    const fetchMock = vi.fn();

    beforeEach(() => {
        fetchMock.mockReset();
        vi.stubGlobal('fetch', fetchMock);
    });

    afterEach(() => {
        vi.unstubAllGlobals();
    });

    it('fetches recommendations with the JWT token and default limit', async () => {
        const recommendations = [{ snippetId: 'snippet-1' }];

        fetchMock.mockResolvedValue({
            ok: true,
            json: async () => recommendations
        });

        const result = await fetchRecommendations('test-token');

        expect(fetchMock).toHaveBeenCalledWith(
            '/api/recommendations?limit=3',
            {
                headers: {
                    Authorization: 'Bearer test-token'
                }
            }
        );

        expect(result).toEqual(recommendations);
    });

    it('supports a custom recommendation limit', async () => {
        fetchMock.mockResolvedValue({
            ok: true,
            json: async () => []
        });

        await fetchRecommendations('test-token', 5);

        expect(fetchMock).toHaveBeenCalledWith(
            '/api/recommendations?limit=5',
            {
                headers: {
                    Authorization: 'Bearer test-token'
                }
            }
        );
    });

    it('returns an empty array when no recommendations are available', async () => {
        fetchMock.mockResolvedValue({
            ok: true,
            json: async () => []
        });

        await expect(fetchRecommendations('test-token'))
            .resolves.toEqual([]);
    });

    it('rejects an invalid recommendations response', async () => {
        fetchMock.mockResolvedValue({
            ok: true,
            json: async () => ({ invalid: true })
        });

        await expect(fetchRecommendations('test-token'))
            .rejects.toThrow('Invalid recommendations response');
    });

    it('preserves the HTTP status when the session expires', async () => {
        fetchMock.mockResolvedValue({
            ok: false,
            status: 401,
            json: async () => ({})
        });

        await expect(fetchRecommendations('test-token'))
            .rejects.toMatchObject({
                status: 401,
                message: 'Failed to load recommendations'
            });
    });

    it('returns a consistent error message for server errors', async () => {
        fetchMock.mockResolvedValue({
            ok: false,
            status: 500
        });

        await expect(fetchRecommendations('test-token'))
            .rejects.toMatchObject({
                status: 500,
                message: 'Server error, try again later'
            });
    });

    it('returns a consistent error message for network failures', async () => {
        fetchMock.mockRejectedValue(new TypeError('Failed to fetch'));

        await expect(fetchRecommendations('test-token'))
            .rejects.toThrow(NETWORK_ERROR_MESSAGE);
    });
});
