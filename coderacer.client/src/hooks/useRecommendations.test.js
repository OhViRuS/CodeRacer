import { act, renderHook, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import useRecommendations from './useRecommendations';
import { fetchRecommendations } from '../api/recommendationsApi';

vi.mock('../api/recommendationsApi', () => ({
    fetchRecommendations: vi.fn()
}));

const recommendation = {
    snippetId: 'snippet-1',
    language: 'Python',
    difficulty: 'Easy',
    topic: 'Loops',
    category: 'Starter',
    reason: 'Great starter challenge.'
};

describe('useRecommendations', () => {
    beforeEach(() => {
        vi.resetAllMocks();
    });

    it('does not fetch recommendations without a token', () => {
        const { result } = renderHook(() => useRecommendations(null));

        expect(fetchRecommendations).not.toHaveBeenCalled();
        expect(result.current.recommendations).toEqual([]);
        expect(result.current.loading).toBe(false);
        expect(result.current.error).toBeNull();
    });

    it('loads recommendations for the authenticated user', async () => {
        fetchRecommendations.mockResolvedValue([recommendation]);

        const { result } = renderHook(() =>
            useRecommendations('test-token')
        );

        expect(result.current.loading).toBe(true);

        await waitFor(() => {
            expect(result.current.loading).toBe(false);
        });

        expect(fetchRecommendations).toHaveBeenCalledWith('test-token');
        expect(result.current.recommendations).toEqual([recommendation]);
        expect(result.current.error).toBeNull();
        expect(result.current.errorStatus).toBeNull();
    });

    it('preserves the error message and HTTP status', async () => {
        fetchRecommendations.mockRejectedValue(
            Object.assign(new Error('Unauthorized'), { status: 401 })
        );

        const { result } = renderHook(() =>
            useRecommendations('test-token')
        );

        await waitFor(() => {
            expect(result.current.loading).toBe(false);
        });

        expect(result.current.recommendations).toEqual([]);
        expect(result.current.error).toBe('Unauthorized');
        expect(result.current.errorStatus).toBe(401);
    });

    it('clears the previous error and fetches again on retry', async () => {
        fetchRecommendations
            .mockRejectedValueOnce(new Error('Network error'))
            .mockResolvedValueOnce([recommendation]);

        const { result } = renderHook(() =>
            useRecommendations('test-token')
        );

        await waitFor(() => {
            expect(result.current.error).toBe('Network error');
        });

        act(() => {
            result.current.retry();
        });

        expect(result.current.loading).toBe(true);
        expect(result.current.error).toBeNull();

        await waitFor(() => {
            expect(result.current.recommendations).toEqual([recommendation]);
        });

        expect(fetchRecommendations).toHaveBeenCalledTimes(2);
        expect(result.current.loading).toBe(false);
    });

    it('clears recommendations when the user logs out', async () => {
        fetchRecommendations.mockResolvedValue([recommendation]);

        const { result, rerender } = renderHook(
            ({ token }) => useRecommendations(token),
            { initialProps: { token: 'test-token' } }
        );

        await waitFor(() => {
            expect(result.current.recommendations).toEqual([recommendation]);
        });

        rerender({ token: null });

        expect(result.current.recommendations).toEqual([]);
        expect(result.current.loading).toBe(false);
        expect(result.current.error).toBeNull();
        expect(fetchRecommendations).toHaveBeenCalledTimes(1);
    });

    it('ignores a stale response after the token changes', async () => {
        let resolveFirstRequest;

        const secondRecommendation = {
            ...recommendation,
            snippetId: 'snippet-2'
        };

        fetchRecommendations
            .mockReturnValueOnce(new Promise(resolve => {
                resolveFirstRequest = resolve;
            }))
            .mockResolvedValueOnce([secondRecommendation]);

        const { result, rerender } = renderHook(
            ({ token }) => useRecommendations(token),
            { initialProps: { token: 'first-token' } }
        );

        rerender({ token: 'second-token' });

        await waitFor(() => {
            expect(result.current.recommendations)
                .toEqual([secondRecommendation]);
        });

        await act(async () => {
            resolveFirstRequest([recommendation]);
        });

        expect(result.current.recommendations)
            .toEqual([secondRecommendation]);

        expect(fetchRecommendations).toHaveBeenNthCalledWith(1, 'first-token');
        expect(fetchRecommendations).toHaveBeenNthCalledWith(2, 'second-token');
    });
});
