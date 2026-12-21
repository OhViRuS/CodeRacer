import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import ResultActions from './ResultActions';

function renderActions(props = {}) {
    const handlers = { onNextSnippet: vi.fn(), onExit: vi.fn(), onLeaveMultiplayer: vi.fn() };
    render(
        <ResultActions
            canGoToNextSnippet={false}
            isWaitingForPlayers={false}
            {...handlers}
            {...props}
        />
    );
    return handlers;
}

describe('ResultActions', () => {
    it('offers the next imported snippet and the way back to the lobby', () => {
        const { onNextSnippet, onExit } = renderActions({ canGoToNextSnippet: true });

        fireEvent.click(screen.getByRole('button', { name: 'Next Snippet' }));
        fireEvent.click(screen.getByRole('button', { name: 'Back to Lobby' }));

        expect(onNextSnippet).toHaveBeenCalledTimes(1);
        expect(onExit).toHaveBeenCalledTimes(1);
    });

    it('lets a player who finished early wait or leave, and shows a race error', () => {
        const { onLeaveMultiplayer } = renderActions({
            isWaitingForPlayers: true,
            error: 'Lost connection to the race.'
        });

        expect(screen.getByText('Waiting for other players to finish...')).toBeInTheDocument();
        expect(screen.getByText('Lost connection to the race.')).toBeInTheDocument();
        expect(screen.queryByRole('button', { name: 'Back to Lobby' })).not.toBeInTheDocument();

        fireEvent.click(screen.getByRole('button', { name: 'Leave Lobby' }));

        expect(onLeaveMultiplayer).toHaveBeenCalledTimes(1);
    });

    it('otherwise only goes back to the lobby', () => {
        const { onExit } = renderActions();

        fireEvent.click(screen.getByRole('button', { name: 'Back to Lobby' }));

        expect(onExit).toHaveBeenCalledTimes(1);
        expect(screen.queryByRole('button', { name: 'Next Snippet' })).not.toBeInTheDocument();
        expect(screen.queryByRole('button', { name: 'Leave Lobby' })).not.toBeInTheDocument();
    });
});
