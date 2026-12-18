import { act, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import PlayerSearch from './PlayerSearch';
import { searchPublicProfiles } from '../api/profileApi';

vi.mock('../api/profileApi', () => ({
    searchPublicProfiles: vi.fn()
}));

async function flush() {
    await act(async () => {});
}

describe('PlayerSearch', () => {
    beforeEach(() => {
        vi.useFakeTimers();
        searchPublicProfiles.mockReset();
    });

    afterEach(() => {
        vi.useRealTimers();
    });

    it('opens on button click, focuses the input, debounces search and selects a player', async () => {
        searchPublicProfiles.mockResolvedValue([
            { id: 'u1', userName: 'ana' },
            { id: 'u2', userName: 'anastasia' }
        ]);
        const onSelectPlayer = vi.fn();

        render(<PlayerSearch onSelectPlayer={onSelectPlayer} />);

        expect(screen.queryByLabelText('Search player by username')).not.toBeInTheDocument();

        fireEvent.click(screen.getByRole('button', { name: 'Search players' }));
        const input = screen.getByLabelText('Search player by username');
        expect(input).toHaveFocus();

        fireEvent.change(input, { target: { value: 'an' } });
        expect(searchPublicProfiles).not.toHaveBeenCalled();

        act(() => {
            vi.advanceTimersByTime(250);
        });
        await flush();

        expect(searchPublicProfiles).toHaveBeenCalledWith('an', 6);
        fireEvent.click(screen.getByRole('button', { name: 'anastasia' }));
        expect(onSelectPlayer).toHaveBeenCalledWith('u2', 'anastasia');
        expect(screen.queryByLabelText('Search player by username')).not.toBeInTheDocument();
    });

    it('caps visible results at 5 and shows an overflow hint when more players match', async () => {
        searchPublicProfiles.mockResolvedValue([
            { id: 'u1', userName: 'har1' },
            { id: 'u2', userName: 'har2' },
            { id: 'u3', userName: 'har3' },
            { id: 'u4', userName: 'har4' },
            { id: 'u5', userName: 'har5' },
            { id: 'u6', userName: 'har6' }
        ]);

        render(<PlayerSearch onSelectPlayer={vi.fn()} />);

        fireEvent.click(screen.getByRole('button', { name: 'Search players' }));
        fireEvent.change(screen.getByLabelText('Search player by username'), {
            target: { value: 'har' }
        });
        act(() => {
            vi.advanceTimersByTime(250);
        });
        await flush();

        expect(screen.getByRole('button', { name: 'har5' })).toBeInTheDocument();
        expect(screen.queryByRole('button', { name: 'har6' })).not.toBeInTheDocument();
        expect(screen.getByText('...')).toBeInTheDocument();
        expect(
            screen.getByText('Showing top 5 matches — keep typing to narrow down.')
        ).toBeInTheDocument();
    });

    it('shows an empty message when no players match and closes on Escape', async () => {
        searchPublicProfiles.mockResolvedValue([]);

        render(<PlayerSearch onSelectPlayer={vi.fn()} />);

        fireEvent.click(screen.getByRole('button', { name: 'Search players' }));
        fireEvent.change(screen.getByLabelText('Search player by username'), {
            target: { value: 'nobody' }
        });
        act(() => {
            vi.advanceTimersByTime(250);
        });
        await flush();

        expect(screen.getByText('No players found.')).toBeInTheDocument();

        fireEvent.keyDown(window, { key: 'Escape' });
        expect(screen.queryByLabelText('Search player by username')).not.toBeInTheDocument();
    });

    it('shows an error alert when searching fails', async () => {
        searchPublicProfiles.mockRejectedValue(new Error('Failed to search players'));

        render(<PlayerSearch onSelectPlayer={vi.fn()} />);

        fireEvent.click(screen.getByRole('button', { name: 'Search players' }));
        fireEvent.change(screen.getByLabelText('Search player by username'), {
            target: { value: 'ana' }
        });
        act(() => {
            vi.advanceTimersByTime(250);
        });
        await flush();

        expect(screen.getByRole('alert')).toHaveTextContent('Failed to search players');
    });
});
