import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import LobbyChat from './LobbyChat';
import { createFakeHubConnection } from '../test/fakeHubConnection';
import useLobbyChatSession from '../hooks/useLobbyChatSession';

function createMessage(overrides = {}) {
    return {
        id: 'message-1',
        lobbyId: 'ABC123',
        connectionId: 'c2',
        userName: 'Ben',
        text: 'bad word',
        censoredText: '*** word',
        sentAt: '2026-12-19T20:00:00Z',
        ...overrides
    };
}

function renderChat(overrides = {}) {
    const connection = createFakeHubConnection();
    connection.connectionId = 'me';
    connection.invoke.mockResolvedValue(undefined);

    render(<TestLobbyChat connection={connection} isConnected={true} {...overrides} />);

    fireEvent.click(screen.getByRole('button', { name: 'Chat' }));

    return connection;
}

function TestLobbyChat({ connection, lobbyId = 'ABC123', isConnected = true }) {
    const session = useLobbyChatSession({
        connection,
        lobbyId
    });

    return <LobbyChat isConnected={isConnected} session={session} />;
}

describe('LobbyChat', () => {
    it('shows an empty state before any messages arrive', () => {
        renderChat();

        expect(screen.getByText('No messages yet. Say hello!')).toBeInTheDocument();
    });

    it('shows received messages with censorship enabled by default', () => {
        const connection = renderChat();

        act(() => {
            connection.emit('ChatMessageReceived', createMessage());
        });

        expect(screen.getByText('Ben')).toBeInTheDocument();
        expect(screen.getByText('*** word')).toBeInTheDocument();
        expect(screen.queryByText('bad word')).not.toBeInTheDocument();
    });

    it('can show the original message when censorship is disabled', () => {
        const connection = renderChat();

        act(() => {
            connection.emit('ChatMessageReceived', createMessage());
        });

        fireEvent.click(screen.getByRole('checkbox', { name: 'Censor language' }));

        expect(screen.getByText('bad word')).toBeInTheDocument();
        expect(screen.queryByText('*** word')).not.toBeInTheDocument();
    });

    it('marks messages sent by the current connection', () => {
        const connection = renderChat();

        act(() => {
            connection.emit(
                'ChatMessageReceived',
                createMessage({
                    connectionId: 'me',
                    userName: 'Ana'
                })
            );
        });

        expect(screen.getByText('You')).toBeInTheDocument();
    });

    it('sends the entered message and clears the input', async () => {
        const connection = renderChat();

        const input = screen.getByRole('textbox', { name: 'Chat message' });

        fireEvent.change(input, {
            target: { value: 'Hello everyone' }
        });

        fireEvent.click(screen.getByRole('button', { name: 'Send' }));

        await waitFor(() => {
            expect(connection.invoke).toHaveBeenCalledWith('SendChatMessage', 'Hello everyone');
        });

        expect(input).toHaveValue('');
    });

    it('shows a server error and keeps the message for retrying', async () => {
        const connection = renderChat();

        connection.invoke.mockRejectedValue(
            new Error(
                "An unexpected error occurred invoking 'SendChatMessage' on the server. HubException: You are sending messages too fast. Wait a few seconds."
            )
        );

        const input = screen.getByRole('textbox', { name: 'Chat message' });

        fireEvent.change(input, {
            target: { value: 'Hello' }
        });

        fireEvent.click(screen.getByRole('button', { name: 'Send' }));

        expect(
            await screen.findByText('You are sending messages too fast. Wait a few seconds.')
        ).toBeInTheDocument();

        expect(input).toHaveValue('Hello');
    });

    it('disables sending while disconnected', () => {
        const connection = createFakeHubConnection();
        connection.connectionId = 'me';

        render(<TestLobbyChat connection={connection} isConnected={false} />);

        fireEvent.click(screen.getByRole('button', { name: 'Chat' }));

        expect(screen.getByRole('textbox', { name: 'Chat message' })).toBeDisabled();
        expect(screen.getByRole('button', { name: 'Send' })).toBeDisabled();
        expect(screen.getByText('Reconnecting...')).toBeInTheDocument();
    });

    it('shows the 200 character limit', () => {
        renderChat();

        const input = screen.getByRole('textbox', { name: 'Chat message' });

        fireEvent.change(input, {
            target: { value: 'a'.repeat(200) }
        });

        expect(screen.getByText('200/200')).toBeInTheDocument();
    });

    it('shows unread message count while closed and clears it when opened', () => {
        const connection = createFakeHubConnection();
        connection.connectionId = 'me';

        render(<TestLobbyChat connection={connection} />);

        act(() => {
            connection.emit(
                'ChatMessageReceived',
                createMessage({
                    id: 'message-1'
                })
            );

            connection.emit(
                'ChatMessageReceived',
                createMessage({
                    id: 'message-2',
                    text: 'Hello again',
                    censoredText: 'Hello again'
                })
            );
        });

        expect(screen.getByLabelText('2 unread messages')).toBeInTheDocument();

        fireEvent.click(screen.getByRole('button', { name: /Chat/ }));

        expect(screen.queryByLabelText('2 unread messages')).not.toBeInTheDocument();

        fireEvent.click(screen.getByRole('button', { name: 'Close chat' }));

        act(() => {
            connection.emit(
                'ChatMessageReceived',
                createMessage({
                    id: 'message-3',
                    text: 'New message',
                    censoredText: 'New message'
                })
            );
        });

        expect(screen.getByLabelText('1 unread message')).toBeInTheDocument();
    });

    it('keeps unread count correct when old messages are trimmed', () => {
        const connection = createFakeHubConnection();
        connection.connectionId = 'me';

        render(<TestLobbyChat connection={connection} />);

        fireEvent.click(screen.getByRole('button', { name: 'Chat' }));

        act(() => {
            for (let index = 1; index <= 100; index += 1) {
                connection.emit(
                    'ChatMessageReceived',
                    createMessage({
                        id: `message-${index}`,
                        text: `Message ${index}`,
                        censoredText: `Message ${index}`
                    })
                );
            }
        });

        fireEvent.click(screen.getByRole('button', { name: 'Close chat' }));

        act(() => {
            for (let index = 101; index <= 105; index += 1) {
                connection.emit(
                    'ChatMessageReceived',
                    createMessage({
                        id: `message-${index}`,
                        text: `Message ${index}`,
                        censoredText: `Message ${index}`
                    })
                );
            }
        });

        expect(screen.getByLabelText('5 unread messages')).toBeInTheDocument();
    });

    it('does not carry read message ids between lobbies', () => {
        const connection = createFakeHubConnection();
        connection.connectionId = 'me';

        const { rerender } = render(<TestLobbyChat connection={connection} lobbyId="AAA111" />);

        act(() => {
            connection.emit(
                'ChatMessageReceived',
                createMessage({
                    id: 'shared-message',
                    lobbyId: 'AAA111'
                })
            );
        });

        fireEvent.click(screen.getByRole('button', { name: /Chat/ }));
        fireEvent.click(screen.getByRole('button', { name: 'Close chat' }));

        rerender(<TestLobbyChat connection={connection} lobbyId="BBB222" />);

        act(() => {
            connection.emit(
                'ChatMessageReceived',
                createMessage({
                    id: 'shared-message',
                    lobbyId: 'BBB222'
                })
            );
        });

        expect(screen.getByLabelText('1 unread message')).toBeInTheDocument();
    });

    it('does not count own messages as unread while closed', () => {
        const connection = createFakeHubConnection();
        connection.connectionId = 'me';

        render(<TestLobbyChat connection={connection} />);

        act(() => {
            connection.emit(
                'ChatMessageReceived',
                createMessage({
                    id: 'message-own',
                    connectionId: 'me',
                    userName: 'Ana'
                })
            );
        });

        expect(screen.queryByText(/unread/i)).not.toBeInTheDocument();
    });

    it('opens and closes the chat', () => {
        const connection = createFakeHubConnection();
        connection.connectionId = 'me';

        render(<TestLobbyChat connection={connection} />);

        fireEvent.click(screen.getByRole('button', { name: 'Chat' }));

        expect(screen.getByRole('heading', { name: 'Lobby Chat' })).toBeInTheDocument();

        fireEvent.click(screen.getByRole('button', { name: 'Close chat' }));

        expect(screen.queryByRole('heading', { name: 'Lobby Chat' })).not.toBeInTheDocument();
    });

    it('does not auto-scroll when the user is reading older messages', () => {
        const connection = renderChat();
        const messages = screen.getByRole('log');

        Object.defineProperty(messages, 'scrollHeight', {
            value: 500,
            configurable: true
        });
        Object.defineProperty(messages, 'clientHeight', {
            value: 160,
            configurable: true
        });

        messages.scrollTop = 100;
        fireEvent.scroll(messages);

        act(() => {
            connection.emit(
                'ChatMessageReceived',
                createMessage({
                    id: 'message-new'
                })
            );
        });

        expect(messages.scrollTop).toBe(100);
    });

    it('auto-scrolls when the user is already near the bottom', () => {
        const connection = renderChat();
        const messages = screen.getByRole('log');

        Object.defineProperty(messages, 'scrollHeight', {
            value: 500,
            configurable: true
        });
        Object.defineProperty(messages, 'clientHeight', {
            value: 160,
            configurable: true
        });

        messages.scrollTop = 320;
        fireEvent.scroll(messages);

        act(() => {
            connection.emit(
                'ChatMessageReceived',
                createMessage({
                    id: 'message-new'
                })
            );
        });

        expect(messages.scrollTop).toBe(500);
    });

    it('keeps own messages marked after the connection id changes', () => {
        const connection = createFakeHubConnection();
        connection.connectionId = 'old-connection';

        render(<TestLobbyChat connection={connection} />);

        fireEvent.click(screen.getByRole('button', { name: 'Chat' }));

        act(() => {
            connection.emit(
                'ChatMessageReceived',
                createMessage({
                    connectionId: 'old-connection',
                    userName: 'Ana'
                })
            );
        });

        expect(screen.getByText('You')).toBeInTheDocument();

        act(() => {
            connection.connectionId = 'new-connection';
        });

        expect(screen.getByText('You')).toBeInTheDocument();
    });

    it('does not mark another player with the same name as own', () => {
        const connection = createFakeHubConnection();
        connection.connectionId = 'me';

        render(<TestLobbyChat connection={connection} />);

        fireEvent.click(screen.getByRole('button', { name: 'Chat' }));

        act(() => {
            connection.emit(
                'ChatMessageReceived',
                createMessage({
                    id: 'same-name-message',
                    connectionId: 'other-connection',
                    userName: 'Ana'
                })
            );
        });

        expect(screen.getByText('Ana')).toBeInTheDocument();
        expect(screen.queryByText('You')).not.toBeInTheDocument();
    });

    it('moves focus into the chat and restores it when closed', () => {
        const connection = createFakeHubConnection();
        connection.connectionId = 'me';

        render(<TestLobbyChat connection={connection} />);

        const toggle = screen.getByRole('button', { name: 'Chat' });

        expect(toggle).toHaveAttribute('aria-expanded', 'false');

        fireEvent.click(toggle);

        expect(screen.getByRole('textbox', { name: 'Chat message' })).toHaveFocus();

        fireEvent.click(screen.getByRole('button', { name: 'Close chat' }));

        expect(screen.getByRole('button', { name: 'Chat' })).toHaveFocus();
    });
});
