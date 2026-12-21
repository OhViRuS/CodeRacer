import { act, renderHook } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import useLobbyChat from './useLobbyChat';
import { createFakeHubConnection } from '../test/fakeHubConnection';

const message = {
    id: 'message-1',
    lobbyId: 'ABC123',
    connectionId: 'c2',
    userName: 'Ben',
    text: 'hello',
    censoredText: 'hello',
    sentAt: '2026-12-19T20:00:00Z'
};

function hubError(text) {
    return new Error(
        `An unexpected error occurred invoking 'SendChatMessage' on the server. HubException: ${text}`
    );
}

describe('useLobbyChat', () => {
    it('receives messages for the current lobby', () => {
        const connection = createFakeHubConnection();
        const { result } = renderHook(() => useLobbyChat(connection, 'ABC123'));

        act(() => {
            connection.emit('ChatMessageReceived', message);
        });

        expect(result.current.messages).toEqual([
            {
                ...message,
                isOwn: false
            }
        ]);
    });

    it('marks messages from the current connection as own', () => {
        const connection = createFakeHubConnection();
        connection.connectionId = 'me';

        const { result } = renderHook(() => useLobbyChat(connection, 'ABC123'));

        act(() => {
            connection.emit('ChatMessageReceived', {
                ...message,
                id: 'own-message',
                connectionId: 'me',
                userName: 'Ana'
            });
        });

        expect(result.current.messages).toEqual([
            {
                ...message,
                id: 'own-message',
                connectionId: 'me',
                userName: 'Ana',
                isOwn: true
            }
        ]);
    });

    it('ignores messages from another lobby', () => {
        const connection = createFakeHubConnection();
        const { result } = renderHook(() => useLobbyChat(connection, 'ABC123'));

        act(() => {
            connection.emit('ChatMessageReceived', {
                ...message,
                id: 'other-message',
                lobbyId: 'OTHER1'
            });
        });

        expect(result.current.messages).toEqual([]);
    });

    it('does not add the same message twice', () => {
        const connection = createFakeHubConnection();
        const { result } = renderHook(() => useLobbyChat(connection, 'ABC123'));

        act(() => {
            connection.emit('ChatMessageReceived', message);
            connection.emit('ChatMessageReceived', message);
        });

        expect(result.current.messages).toHaveLength(1);
    });

    it('sends a message through the race hub', async () => {
        const connection = createFakeHubConnection();
        connection.invoke.mockResolvedValue(undefined);

        const { result } = renderHook(() => useLobbyChat(connection, 'ABC123'));

        let sent;

        await act(async () => {
            sent = await result.current.sendMessage('  Hello lobby  ');
        });

        expect(sent).toBe(true);
        expect(connection.invoke).toHaveBeenCalledWith('SendChatMessage', 'Hello lobby');
        expect(result.current.error).toBeNull();
    });

    it('shows only the server part of a HubException', async () => {
        const connection = createFakeHubConnection();
        connection.invoke.mockRejectedValue(
            hubError('You are sending messages too fast. Wait a few seconds.')
        );

        const { result } = renderHook(() => useLobbyChat(connection, 'ABC123'));

        await act(async () => {
            await result.current.sendMessage('Hello');
        });

        expect(result.current.error).toBe('You are sending messages too fast. Wait a few seconds.');
    });

    it('rejects empty messages without invoking the server', async () => {
        const connection = createFakeHubConnection();
        const { result } = renderHook(() => useLobbyChat(connection, 'ABC123'));

        let sent;

        await act(async () => {
            sent = await result.current.sendMessage('   ');
        });

        expect(sent).toBe(false);
        expect(connection.invoke).not.toHaveBeenCalled();
        expect(result.current.error).toBe('The message cannot be empty.');
    });

    it('removes its event listener when unmounted', () => {
        const connection = createFakeHubConnection();

        const { unmount } = renderHook(() => useLobbyChat(connection, 'ABC123'));

        expect(connection.handlerCount('ChatMessageReceived')).toBe(1);

        unmount();

        expect(connection.handlerCount('ChatMessageReceived')).toBe(0);
    });

    it('clears messages when the lobby changes', () => {
        const connection = createFakeHubConnection();

        const { result, rerender } = renderHook(
            ({ lobbyId }) => useLobbyChat(connection, lobbyId),
            {
                initialProps: {
                    lobbyId: 'AAA111'
                }
            }
        );

        act(() => {
            connection.emit('ChatMessageReceived', {
                ...message,
                lobbyId: 'AAA111'
            });
        });

        expect(result.current.messages).toHaveLength(1);

        rerender({
            lobbyId: undefined
        });

        expect(result.current.messages).toEqual([]);

        rerender({
            lobbyId: 'BBB222'
        });

        expect(result.current.messages).toEqual([]);

        act(() => {
            connection.emit('ChatMessageReceived', {
                ...message,
                id: 'message-b',
                lobbyId: 'BBB222'
            });
        });

        expect(result.current.messages).toEqual([
            {
                ...message,
                id: 'message-b',
                lobbyId: 'BBB222',
                isOwn: false
            }
        ]);
    });
});
