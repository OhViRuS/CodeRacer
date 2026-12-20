import { StrictMode } from 'react';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import Lobby from './Lobby';

vi.mock('./CodeSnippetDisplay', () => ({
    default: () => <div data-testid="snippet-display" />
}));

vi.mock('./SourceFileImport', () => ({
    default: () => <div data-testid="source-file-import" />
}));

vi.mock('./Recommendations', () => ({
    default: () => <div data-testid="recommendations" />
}));

vi.mock('./AuthPanel', () => ({
    default: () => <div data-testid="auth-panel" />
}));

vi.mock('./LobbyChat', () => ({
    default: ({ lobbyId }) => <div data-testid="lobby-chat">{lobbyId}</div>
}));

function createLobbyState(overrides = {}) {
    return {
        lobby: null,
        error: null,
        createLobby: vi.fn().mockResolvedValue(true),
        joinLobby: vi.fn().mockResolvedValue(true),
        closeLobby: vi.fn().mockResolvedValue(true),
        leaveLobby: vi.fn().mockResolvedValue(true),
        startGame: vi.fn().mockResolvedValue(true),
        clearError: vi.fn(),
        ...overrides
    };
}

function createBaseProps(overrides = {}) {
    return {
        onStartImportedChallenge: vi.fn(),
        onStartRecommendedChallenge: vi.fn(),
        recommendationsVersion: 0,
        token: null,
        onSessionExpired: vi.fn(),
        user: null,
        isSessionLoading: false,
        isAuthenticating: false,
        onLogin: vi.fn(),
        onRegister: vi.fn(),
        onLogout: vi.fn(),
        raceConnection: { connectionId: 'conn-1' },
        isRaceConnected: true,
        connectionError: null,
        lobbyState: createLobbyState(),
        ...overrides
    };
}

describe('Lobby invite links', () => {
    afterEach(() => {
        window.history.replaceState(null, '', '/');
        vi.restoreAllMocks();
    });

    it('auto-joins a logged-in user when opening an invite link', async () => {
        window.history.replaceState(null, '', '/?lobby=ROOM42');
        const lobbyState = createLobbyState();

        render(
            <Lobby
                {...createBaseProps({
                    token: 'jwt-token',
                    user: { id: 1, userName: 'Jonas' },
                    lobbyState
                })}
            />
        );

        await waitFor(() => {
            expect(lobbyState.joinLobby).toHaveBeenCalledWith('ROOM42', 'Jonas');
        });
        expect(window.location.search).toBe('');
    });

    it('preserves invite URL and lets the user retry when auto-join fails', async () => {
        window.history.replaceState(null, '', '/?lobby=ROOM42');
        const lobbyState = createLobbyState({
            error: "Lobby 'ROOM42' was not found.",
            joinLobby: vi.fn().mockResolvedValueOnce(false).mockResolvedValueOnce(true)
        });

        render(
            <Lobby
                {...createBaseProps({
                    token: 'jwt-token',
                    user: { id: 1, userName: 'Jonas' },
                    lobbyState
                })}
            />
        );

        await waitFor(() => {
            expect(lobbyState.joinLobby).toHaveBeenCalledTimes(1);
            expect(screen.getByText("Lobby 'ROOM42' was not found.")).toBeInTheDocument();
            expect(screen.getByRole('button', { name: 'Retry' })).toBeEnabled();
            expect(screen.getByRole('button', { name: 'Cancel' })).toBeEnabled();
        });

        expect(window.location.search).toBe('?lobby=ROOM42');

        fireEvent.click(screen.getByRole('button', { name: 'Retry' }));

        await waitFor(() => {
            expect(lobbyState.joinLobby).toHaveBeenCalledTimes(2);
            expect(lobbyState.joinLobby).toHaveBeenLastCalledWith('ROOM42', 'Jonas');
        });
        expect(window.location.search).toBe('');
    });

    it('clears invite URL when cancelling a failed auto-join', async () => {
        window.history.replaceState(null, '', '/?lobby=ROOM42');
        const lobbyState = createLobbyState({
            error: 'This lobby is full.',
            joinLobby: vi.fn().mockResolvedValue(false)
        });

        render(
            <Lobby
                {...createBaseProps({
                    token: 'jwt-token',
                    user: { id: 1, userName: 'Jonas' },
                    lobbyState
                })}
            />
        );

        await waitFor(() => {
            expect(screen.getByRole('button', { name: 'Cancel' })).toBeEnabled();
        });

        expect(window.location.search).toBe('?lobby=ROOM42');

        fireEvent.click(screen.getByRole('button', { name: 'Cancel' }));

        expect(window.location.search).toBe('');
        expect(screen.getByRole('button', { name: 'Create Lobby' })).toBeInTheDocument();
    });

    it('shows a joining screen instead of flashing the landing view while connecting', () => {
        window.history.replaceState(null, '', '/?lobby=ROOM42');

        render(
            <Lobby
                {...createBaseProps({
                    token: 'jwt-token',
                    isSessionLoading: true,
                    isRaceConnected: false
                })}
            />
        );

        expect(screen.getByRole('heading', { name: 'Joining Lobby' })).toBeInTheDocument();
        expect(screen.queryByRole('button', { name: 'Create Lobby' })).not.toBeInTheDocument();
        expect(screen.queryByTestId('auth-panel')).not.toBeInTheDocument();
    });

    it('opens the guest join modal immediately and queues join until connected', async () => {
        window.history.replaceState(null, '', '/?lobby=ROOM42');
        const lobbyState = createLobbyState();
        const props = createBaseProps({ lobbyState, isRaceConnected: false });

        const { rerender } = render(<Lobby {...props} />);

        expect(screen.getByPlaceholderText('Enter lobby ID or invite link')).toHaveValue('ROOM42');
        fireEvent.change(screen.getByPlaceholderText('Enter your name'), {
            target: { value: 'FastGuest' }
        });
        fireEvent.click(screen.getByRole('button', { name: 'Join' }));

        expect(screen.getByRole('button', { name: 'Connecting...' })).toBeDisabled();
        expect(lobbyState.joinLobby).not.toHaveBeenCalled();

        rerender(<Lobby {...props} isRaceConnected={true} />);

        await waitFor(() => {
            expect(lobbyState.joinLobby).toHaveBeenCalledWith('ROOM42', 'FastGuest');
        });
    });

    it('queues Create Lobby for a logged-in user until SignalR connects', async () => {
        const lobbyState = createLobbyState();
        const props = createBaseProps({
            token: 'jwt-token',
            user: { id: 1, userName: 'Jonas' },
            isRaceConnected: false,
            lobbyState
        });

        const { rerender } = render(<Lobby {...props} />);

        const createButton = screen.getByRole('button', { name: 'Create Lobby' });
        expect(createButton).toBeEnabled();

        fireEvent.click(createButton);
        expect(screen.getByRole('button', { name: 'Connecting...' })).toBeDisabled();
        expect(lobbyState.createLobby).not.toHaveBeenCalled();

        rerender(<Lobby {...props} isRaceConnected={true} />);

        await waitFor(() => {
            expect(lobbyState.createLobby).toHaveBeenCalledWith('Jonas');
        });
    });

    it('disables Join Lobby while a queued Create Lobby request is in flight', async () => {
        let resolveCreate;
        const lobbyState = createLobbyState({
            createLobby: vi.fn().mockImplementation(
                () =>
                    new Promise(resolve => {
                        resolveCreate = resolve;
                    })
            )
        });
        const props = createBaseProps({
            token: 'jwt-token',
            user: { id: 1, userName: 'Jonas' },
            isRaceConnected: false,
            lobbyState
        });

        const { rerender } = render(<Lobby {...props} />);

        fireEvent.click(screen.getByRole('button', { name: 'Create Lobby' }));
        expect(screen.getByRole('button', { name: 'Join Lobby' })).toBeEnabled();

        rerender(<Lobby {...props} isRaceConnected={true} />);

        await waitFor(() => {
            expect(lobbyState.createLobby).toHaveBeenCalledWith('Jonas');
            expect(screen.getByRole('button', { name: 'Join Lobby' })).toBeDisabled();
        });

        rerender(<Lobby {...props} isRaceConnected={false} />);
        expect(screen.getByRole('button', { name: 'Join Lobby' })).toBeDisabled();

        resolveCreate(false);

        await waitFor(() => {
            expect(screen.getByRole('button', { name: 'Join Lobby' })).toBeEnabled();
        });
    });

    it('clears queued Create Lobby state if the user logs out before SignalR connects', () => {
        const lobbyState = createLobbyState();
        const props = createBaseProps({
            token: 'jwt-token',
            user: { id: 1, userName: 'Jonas' },
            isRaceConnected: false,
            lobbyState
        });

        const { rerender } = render(<Lobby {...props} />);

        fireEvent.click(screen.getByRole('button', { name: 'Create Lobby' }));
        expect(screen.getByRole('button', { name: 'Connecting...' })).toBeDisabled();

        rerender(<Lobby {...props} token={null} user={null} />);

        expect(screen.getByRole('button', { name: 'Create Lobby' })).toBeEnabled();
    });

    it('opens guest Create Lobby immediately and queues creation until connected', async () => {
        const lobbyState = createLobbyState();
        const props = createBaseProps({ isRaceConnected: false, lobbyState });

        const { rerender } = render(<Lobby {...props} />);

        fireEvent.click(screen.getByRole('button', { name: 'Create Lobby' }));
        fireEvent.change(screen.getByPlaceholderText('Enter your name'), {
            target: { value: 'SoloGuest' }
        });
        fireEvent.click(screen.getByRole('button', { name: 'Create' }));

        expect(screen.getByRole('button', { name: 'Connecting...' })).toBeDisabled();
        expect(lobbyState.createLobby).not.toHaveBeenCalled();

        rerender(<Lobby {...props} isRaceConnected={true} />);

        await waitFor(() => {
            expect(lobbyState.createLobby).toHaveBeenCalledWith('SoloGuest');
        });
    });

    it('resets Create Lobby button under StrictMode when queued creation fails', async () => {
        const lobbyState = createLobbyState({
            createLobby: vi.fn().mockResolvedValue(false)
        });
        const props = createBaseProps({ isRaceConnected: false, lobbyState });

        const { rerender } = render(
            <StrictMode>
                <Lobby {...props} />
            </StrictMode>
        );

        fireEvent.click(screen.getByRole('button', { name: 'Create Lobby' }));
        fireEvent.change(screen.getByPlaceholderText('Enter your name'), {
            target: { value: 'haroldas' }
        });
        fireEvent.click(screen.getByRole('button', { name: 'Create' }));

        rerender(
            <StrictMode>
                <Lobby {...props} isRaceConnected={true} />
            </StrictMode>
        );

        await waitFor(() => {
            expect(lobbyState.createLobby).toHaveBeenCalledTimes(1);
            expect(screen.getByRole('button', { name: 'Create' })).toBeEnabled();
        });
    });

    it('opens the join modal pre-filled for a guest visiting an invite link', async () => {
        window.history.replaceState(null, '', '/?lobby=ROOM42');
        const lobbyState = createLobbyState();

        render(<Lobby {...createBaseProps({ lobbyState })} />);

        const lobbyIdInput = screen.getByPlaceholderText('Enter lobby ID or invite link');
        const nameInput = screen.getByPlaceholderText('Enter your name');

        expect(lobbyIdInput).toHaveValue('ROOM42');

        fireEvent.change(nameInput, { target: { value: 'GuestPlayer' } });
        fireEvent.click(screen.getByRole('button', { name: 'Join' }));

        await waitFor(() => {
            expect(lobbyState.joinLobby).toHaveBeenCalledWith('ROOM42', 'GuestPlayer');
        });
        expect(window.location.search).toBe('');
    });

    it('auto-joins after a guest dismisses the invite modal and logs in', async () => {
        window.history.replaceState(null, '', '/?lobby=ROOM42');
        const lobbyState = createLobbyState();
        const props = createBaseProps({ lobbyState });

        const { rerender } = render(<Lobby {...props} />);

        expect(screen.getByPlaceholderText('Enter lobby ID or invite link')).toHaveValue('ROOM42');
        fireEvent.click(screen.getByRole('button', { name: 'Cancel' }));
        expect(lobbyState.joinLobby).not.toHaveBeenCalled();

        rerender(
            <Lobby
                {...props}
                token="jwt-token"
                user={{ id: 7, userName: 'LoggedInUser' }}
                isRaceConnected={true}
            />
        );

        await waitFor(() => {
            expect(lobbyState.joinLobby).toHaveBeenCalledWith('ROOM42', 'LoggedInUser');
        });
        expect(window.location.search).toBe('');
    });

    it('copies the invite link from the lobby card', async () => {
        const writeText = vi.fn().mockResolvedValue(undefined);
        Object.defineProperty(navigator, 'clipboard', {
            configurable: true,
            value: { writeText }
        });

        const lobbyState = createLobbyState({
            lobby: {
                id: 'ROOM42',
                hostConnectionId: 'conn-1',
                hostUserName: 'Jonas',
                players: [{ connectionId: 'conn-1', userName: 'Jonas' }]
            }
        });

        render(<Lobby {...createBaseProps({ lobbyState })} />);

        expect(screen.queryByRole('button', { name: 'Copy ID' })).not.toBeInTheDocument();

        fireEvent.click(screen.getByRole('button', { name: 'Copy Invite Link' }));
        await waitFor(() => {
            expect(writeText).toHaveBeenCalledWith(`${window.location.origin}/?lobby=ROOM42`);
            expect(screen.getByRole('button', { name: 'Copied Link!' })).toBeInTheDocument();
        });
    });

    it('shows source file import only to the lobby host, not to joined players', () => {
        const lobby = {
            id: 'ROOM42',
            hostConnectionId: 'conn-1',
            hostUserName: 'Jonas',
            players: [
                { connectionId: 'conn-1', userName: 'Jonas' },
                { connectionId: 'conn-2', userName: 'Guest' }
            ]
        };

        const { rerender } = render(
            <Lobby
                {...createBaseProps({
                    raceConnection: { connectionId: 'conn-1' },
                    lobbyState: createLobbyState({ lobby })
                })}
            />
        );

        expect(screen.getByTestId('source-file-import')).toBeInTheDocument();

        rerender(
            <Lobby
                {...createBaseProps({
                    raceConnection: { connectionId: 'conn-2' },
                    lobbyState: createLobbyState({ lobby })
                })}
            />
        );

        expect(screen.queryByTestId('source-file-import')).not.toBeInTheDocument();
    });

    it('shows the chat while the player is inside a lobby', () => {
        const lobbyState = createLobbyState({
            lobby: {
                id: 'ROOM42',
                hostConnectionId: 'conn-1',
                hostUserName: 'Jonas',
                players: [{ connectionId: 'conn-1', userName: 'Jonas' }]
            }
        });

        render(
            <Lobby
                {...createBaseProps({
                    lobbyState
                })}
            />
        );

        expect(screen.getByTestId('lobby-chat')).toHaveTextContent('ROOM42');
    });
});
