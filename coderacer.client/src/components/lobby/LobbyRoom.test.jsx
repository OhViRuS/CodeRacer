import { fireEvent, render, screen } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import LobbyRoom from './LobbyRoom';
import JoiningLobby from './JoiningLobby';

// The snippet picker loads snippets from the server; here it only reports a chosen snippet.
vi.mock('../CodeSnippetDisplay', () => ({
    default: ({ onSnippetLoaded }) => (
        <button type="button" onClick={() => onSnippetLoaded('snippet-1')}>
            Pick snippet
        </button>
    )
}));

const lobby = {
    id: 'ABC123',
    hostUserName: 'ana',
    hostConnectionId: 'host',
    players: [
        { connectionId: 'host', userName: 'ana' },
        { connectionId: 'c2', userName: 'ben' }
    ]
};

function renderRoom(props = {}) {
    const handlers = {
        onStartGame: vi.fn(),
        onCloseLobby: vi.fn(),
        onLeaveLobby: vi.fn(),
        onCopyInviteLink: vi.fn()
    };

    render(
        <LobbyRoom
            lobby={lobby}
            isHost
            error={null}
            isLinkCopied={false}
            {...handlers}
            {...props}
        />
    );

    return handlers;
}

describe('LobbyRoom', () => {
    beforeEach(() => {
        localStorage.clear();
    });

    it('shows the code, the host and every player', () => {
        renderRoom();

        expect(screen.getByText('ABC123')).toBeInTheDocument();
        expect(screen.getByText('Host:').closest('p')).toHaveTextContent('Host: ana');
        expect(screen.getAllByRole('listitem').map(item => item.textContent)).toEqual([
            'ana',
            'ben'
        ]);
    });

    it('lets the host start only once a snippet is chosen', () => {
        const { onStartGame } = renderRoom();

        expect(screen.getByRole('button', { name: 'Start Game' })).toBeDisabled();

        fireEvent.click(screen.getByRole('button', { name: 'Pick snippet' }));
        fireEvent.click(screen.getByRole('button', { name: 'Start Game' }));

        expect(onStartGame).toHaveBeenCalledWith('snippet-1');
    });

    it('asks the host to confirm before closing the lobby', () => {
        const { onCloseLobby } = renderRoom();

        fireEvent.click(screen.getByRole('button', { name: 'Close Lobby' }));
        expect(onCloseLobby).not.toHaveBeenCalled();

        const closeButtons = screen.getAllByRole('button', { name: 'Close Lobby' });
        fireEvent.click(closeButtons[closeButtons.length - 1]);

        expect(onCloseLobby).toHaveBeenCalledTimes(1);
    });

    it('gives other players a waiting message and a way to leave', () => {
        const { onLeaveLobby } = renderRoom({ isHost: false });

        expect(screen.queryByRole('button', { name: 'Start Game' })).not.toBeInTheDocument();
        expect(screen.queryByRole('button', { name: 'Pick snippet' })).not.toBeInTheDocument();
        expect(screen.getByRole('status')).toHaveTextContent(
            'Waiting for ana to start the game...'
        );

        fireEvent.click(screen.getByRole('button', { name: 'Leave Lobby' }));
        expect(onLeaveLobby).toHaveBeenCalledTimes(1);
    });

    it('copies the invite link and confirms it', () => {
        const { onCopyInviteLink } = renderRoom();

        fireEvent.click(screen.getByRole('button', { name: 'Copy Invite Link' }));
        expect(onCopyInviteLink).toHaveBeenCalledWith('ABC123');
    });

    it('shows that the link was copied and any lobby error', () => {
        renderRoom({
            isLinkCopied: true,
            error: 'Only the host can start the race.'
        });

        expect(screen.getByRole('button', { name: 'Copied Link!' })).toBeInTheDocument();
        expect(screen.getByText('Only the host can start the race.')).toBeInTheDocument();
    });

    it('makes registered players clickable to view their profile, but not guests', () => {
        const onSelectPlayer = vi.fn();
        renderRoom({
            lobby: {
                ...lobby,
                players: [
                    { connectionId: 'host', userName: 'ana', userId: 'u1' },
                    { connectionId: 'c2', userName: 'guest-ben', userId: null }
                ]
            },
            onSelectPlayer
        });

        fireEvent.click(screen.getByRole('button', { name: 'ana' }));
        expect(onSelectPlayer).toHaveBeenCalledWith('u1', 'ana');
        expect(screen.queryByRole('button', { name: 'guest-ben' })).not.toBeInTheDocument();
        expect(screen.getByText('guest-ben')).toBeInTheDocument();
    });
});

describe('JoiningLobby', () => {
    function renderJoining(props = {}) {
        const handlers = { onCancel: vi.fn(), onRetry: vi.fn() };
        render(
            <JoiningLobby
                lobbyId="INV123"
                status="connecting"
                error={null}
                connectionError={null}
                {...handlers}
                {...props}
            />
        );
        return handlers;
    }

    it('shows that it is connecting and can be cancelled', () => {
        const { onCancel } = renderJoining();

        expect(screen.getByText(/Connecting to lobby/)).toHaveTextContent(
            'Connecting to lobby INV123...'
        );
        fireEvent.click(screen.getByRole('button', { name: 'Cancel' }));
        expect(onCancel).toHaveBeenCalledTimes(1);
        expect(screen.queryByRole('button', { name: 'Retry' })).not.toBeInTheDocument();
    });

    it('blocks Cancel while the join request runs', () => {
        renderJoining({ status: 'joining', connectionError: 'offline' });

        expect(screen.getByText(/Joining lobby/)).toBeInTheDocument();
        expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled();
        expect(
            screen.getByText('Unable to connect to the race server. Retrying...')
        ).toBeInTheDocument();
    });

    it('offers Retry after a failed join', () => {
        const { onRetry } = renderJoining({ status: 'failed', error: 'Lobby is full.' });

        expect(screen.getByText(/Could not join lobby/)).toHaveTextContent(
            'Could not join lobby INV123.'
        );
        expect(screen.getByText('Lobby is full.')).toBeInTheDocument();
        fireEvent.click(screen.getByRole('button', { name: 'Retry' }));
        expect(onRetry).toHaveBeenCalledTimes(1);
    });
});
