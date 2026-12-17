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
        onLeaveLobby: vi.fn()
    };
    const invite = { isLinkCopied: false, copyInviteLink: vi.fn() };

    render(
        <LobbyRoom lobby={lobby} isHost error={null} invite={invite} {...handlers} {...props} />
    );

    return { ...handlers, invite };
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

    it('gives other players only a way to leave', () => {
        const { onLeaveLobby } = renderRoom({ isHost: false });

        expect(screen.queryByRole('button', { name: 'Start Game' })).not.toBeInTheDocument();
        expect(screen.queryByRole('button', { name: 'Pick snippet' })).not.toBeInTheDocument();

        fireEvent.click(screen.getByRole('button', { name: 'Leave Lobby' }));
        expect(onLeaveLobby).toHaveBeenCalledTimes(1);
    });

    it('copies the invite link and confirms it', () => {
        const { invite } = renderRoom();

        fireEvent.click(screen.getByRole('button', { name: 'Copy Invite Link' }));
        expect(invite.copyInviteLink).toHaveBeenCalledWith('ABC123');
    });

    it('shows that the link was copied and any lobby error', () => {
        renderRoom({
            invite: { isLinkCopied: true, copyInviteLink: vi.fn() },
            error: 'Only the host can start the race.'
        });

        expect(screen.getByRole('button', { name: 'Copied Link!' })).toBeInTheDocument();
        expect(screen.getByText('Only the host can start the race.')).toBeInTheDocument();
    });
});

describe('JoiningLobby', () => {
    function invite(overrides = {}) {
        return {
            invitedLobbyId: 'INV123',
            isInviteJoinFailed: false,
            isInviteJoinInFlight: false,
            cancelInviteJoin: vi.fn(),
            retryInviteJoin: vi.fn(),
            ...overrides
        };
    }

    it('shows that it is connecting and can be cancelled', () => {
        const pending = invite();
        render(<JoiningLobby invite={pending} error={null} connectionError={null} />);

        expect(screen.getByText(/Connecting to lobby/)).toHaveTextContent(
            'Connecting to lobby INV123...'
        );
        fireEvent.click(screen.getByRole('button', { name: 'Cancel' }));
        expect(pending.cancelInviteJoin).toHaveBeenCalledTimes(1);
    });

    it('blocks Cancel while the join request runs', () => {
        render(
            <JoiningLobby
                invite={invite({ isInviteJoinInFlight: true })}
                error={null}
                connectionError="offline"
            />
        );

        expect(screen.getByText(/Joining lobby/)).toBeInTheDocument();
        expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled();
        expect(
            screen.getByText('Unable to connect to the race server. Retrying...')
        ).toBeInTheDocument();
    });

    it('offers Retry after a failed join', () => {
        const failed = invite({ isInviteJoinFailed: true });
        render(<JoiningLobby invite={failed} error="Lobby is full." connectionError={null} />);

        expect(screen.getByText(/Could not join lobby/)).toHaveTextContent(
            'Could not join lobby INV123.'
        );
        expect(screen.getByText('Lobby is full.')).toBeInTheDocument();
        fireEvent.click(screen.getByRole('button', { name: 'Retry' }));
        expect(failed.retryInviteJoin).toHaveBeenCalledTimes(1);
    });
});
