import { StrictMode } from 'react';
import { renderHook, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { HubConnectionState } from '@microsoft/signalr';
import { createRaceHubConnection } from '../api/raceHubApi';
import { useRaceHub } from './useRaceHub';

vi.mock('../api/raceHubApi', () => ({
    createRaceHubConnection: vi.fn()
}));

function createMockConnection() {
    const connection = {
        state: HubConnectionState.Disconnected,
        onclose: vi.fn(),
        start: vi.fn().mockImplementation(async () => {
            connection.state = HubConnectionState.Connected;
        }),
        stop: vi.fn().mockImplementation(async () => {
            connection.state = HubConnectionState.Disconnected;
        })
    };

    return connection;
}

describe('useRaceHub', () => {
    afterEach(() => {
        vi.clearAllMocks();
    });

    it('starts only one SignalR connection under React StrictMode', async () => {
        const connection = createMockConnection();
        createRaceHubConnection.mockReturnValue(connection);

        const { result, unmount } = renderHook(() => useRaceHub('jwt-token'), {
            wrapper: StrictMode
        });

        await waitFor(() => {
            expect(result.current.isConnected).toBe(true);
        });

        expect(createRaceHubConnection).toHaveBeenCalledTimes(1);
        expect(connection.start).toHaveBeenCalledTimes(1);
        expect(connection.stop).not.toHaveBeenCalled();

        unmount();

        expect(connection.stop).toHaveBeenCalledTimes(1);
    });

    it('cleanly stops on pagehide and reconnects on bfcache pageshow', async () => {
        const firstConnection = createMockConnection();
        const secondConnection = createMockConnection();
        createRaceHubConnection
            .mockReturnValueOnce(firstConnection)
            .mockReturnValueOnce(secondConnection);

        const { result } = renderHook(() => useRaceHub(null));

        await waitFor(() => {
            expect(result.current.isConnected).toBe(true);
        });

        window.dispatchEvent(new Event('pagehide'));

        expect(firstConnection.stop).toHaveBeenCalledTimes(1);
        await waitFor(() => {
            expect(result.current.isConnected).toBe(false);
        });

        const pageShowEvent = new Event('pageshow');
        Object.defineProperty(pageShowEvent, 'persisted', { value: true });
        window.dispatchEvent(pageShowEvent);

        await waitFor(() => {
            expect(result.current.isConnected).toBe(true);
            expect(result.current.connection).toBe(secondConnection);
        });
    });
});
