import { act, renderHook } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import usePasswordResetAvailability, { RETRY_DELAYS_MS } from './usePasswordResetAvailability';
import { fetchPasswordResetAvailability } from '../api/authApi';

vi.mock('../api/authApi', () => ({ fetchPasswordResetAvailability: vi.fn() }));

const failure = () => Promise.reject(new Error('Unable to reach server. Try again later.'));

async function waitFor(ms) {
    await act(async () => {
        await vi.advanceTimersByTimeAsync(ms);
    });
}

describe('usePasswordResetAvailability', () => {
    beforeEach(() => {
        vi.useFakeTimers();
        fetchPasswordResetAvailability.mockReset();
    });

    afterEach(() => {
        vi.useRealTimers();
    });

    it('is false until the server answers, then follows the answer', async () => {
        fetchPasswordResetAvailability.mockResolvedValue(true);

        const { result } = renderHook(() => usePasswordResetAvailability());
        expect(result.current).toBe(false);

        await waitFor(0);
        expect(result.current).toBe(true);
    });

    it('does not ask again after a real "no"', async () => {
        fetchPasswordResetAvailability.mockResolvedValue(false);

        const { result } = renderHook(() => usePasswordResetAvailability());
        await waitFor(60000);

        expect(result.current).toBe(false);
        expect(fetchPasswordResetAvailability).toHaveBeenCalledTimes(1);
    });

    it('tries again after a failed check', async () => {
        fetchPasswordResetAvailability.mockImplementationOnce(failure).mockResolvedValue(true);

        const { result } = renderHook(() => usePasswordResetAvailability());
        await waitFor(0);
        expect(result.current).toBe(false);

        await waitFor(RETRY_DELAYS_MS[0]);
        expect(result.current).toBe(true);
        expect(fetchPasswordResetAvailability).toHaveBeenCalledTimes(2);
    });

    it('gives up after the last retry and stays hidden', async () => {
        fetchPasswordResetAvailability.mockImplementation(failure);

        const { result } = renderHook(() => usePasswordResetAvailability());
        await waitFor(60000);

        expect(result.current).toBe(false);
        expect(fetchPasswordResetAvailability).toHaveBeenCalledTimes(RETRY_DELAYS_MS.length + 1);
    });

    it('stops retrying once the component is gone', async () => {
        fetchPasswordResetAvailability.mockImplementation(failure);

        const { unmount } = renderHook(() => usePasswordResetAvailability());
        await waitFor(0);
        unmount();
        await waitFor(60000);

        expect(fetchPasswordResetAvailability).toHaveBeenCalledTimes(1);
    });
});
