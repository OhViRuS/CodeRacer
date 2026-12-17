import { act, renderHook, waitFor } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import useQueuedAction from './useQueuedAction';

describe('useQueuedAction', () => {
    it('keeps isInFlight true if SignalR disconnects while a queued request is still running', async () => {
        let resolveAction;
        const action = vi.fn().mockImplementation(
            () =>
                new Promise(resolve => {
                    resolveAction = resolve;
                })
        );
        const onSuccess = vi.fn();

        const { result, rerender } = renderHook(
            ({ isConnected }) =>
                useQueuedAction({
                    isActive: true,
                    isConnected,
                    action,
                    onSuccess
                }),
            { initialProps: { isConnected: false } }
        );

        act(() => {
            void result.current.run('SoloGuest');
        });

        expect(result.current.isWaitingForConnection).toBe(true);
        expect(result.current.isInFlight).toBe(false);

        rerender({ isConnected: true });

        await waitFor(() => {
            expect(action).toHaveBeenCalledWith('SoloGuest');
            expect(result.current.isInFlight).toBe(true);
        });

        rerender({ isConnected: false });

        expect(result.current.isInFlight).toBe(true);
        expect(result.current.isWaitingForConnection).toBe(false);

        act(() => {
            result.current.cancel();
        });
        expect(result.current.isInFlight).toBe(true);

        await act(async () => {
            resolveAction(true);
        });

        await waitFor(() => {
            expect(result.current.isInFlight).toBe(false);
            expect(result.current.isBusy).toBe(false);
            expect(onSuccess).toHaveBeenCalledTimes(1);
        });
    });

    it('clears a waiting queued action when isActive turns false', () => {
        const action = vi.fn().mockResolvedValue(true);

        const { result, rerender } = renderHook(
            ({ isActive }) =>
                useQueuedAction({
                    isActive,
                    isConnected: false,
                    action
                }),
            { initialProps: { isActive: true } }
        );

        act(() => {
            void result.current.run('Jonas');
        });

        expect(result.current.isWaitingForConnection).toBe(true);
        expect(result.current.isBusy).toBe(true);

        rerender({ isActive: false });

        expect(result.current.isWaitingForConnection).toBe(false);
        expect(result.current.isBusy).toBe(false);
        expect(action).not.toHaveBeenCalled();
    });
});
