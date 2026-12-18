import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import LeaderboardPanel from './LeaderboardPanel';
import { fetchLeaderboard } from '../api/leaderboardApi';
import { fetchDifficulties, fetchLanguages, fetchTopics } from '../api/codeSnippetsApi';

// These describe today's behaviour so the planned split into a useLeaderboard hook
// and a presentational table can be checked against them.

vi.mock('../api/leaderboardApi', () => ({ fetchLeaderboard: vi.fn() }));
vi.mock('../api/codeSnippetsApi', () => ({
    fetchLanguages: vi.fn(),
    fetchDifficulties: vi.fn(),
    fetchTopics: vi.fn()
}));

const rows = [
    {
        rank: 1,
        userId: 'u1',
        raceResultId: 'r1',
        userName: 'ana',
        typingSpeed: 91.25,
        accuracy: 98.4,
        completionTime: '00:00:12.3400000',
        mistakes: 1,
        createdAt: '2026-12-17T10:00:00Z'
    },
    {
        rank: 4,
        userId: 'u2',
        raceResultId: 'r2',
        userName: 'ben',
        typingSpeed: 60,
        accuracy: 90,
        completionTime: '00:00:20',
        mistakes: 4,
        createdAt: '2026-12-16T09:00:00Z'
    }
];

function lastLeaderboardQuery() {
    return fetchLeaderboard.mock.calls.at(-1)[0];
}

async function renderPanel() {
    render(<LeaderboardPanel />);
    await screen.findByRole('table');
}

describe('LeaderboardPanel', () => {
    beforeEach(() => {
        vi.resetAllMocks();
        fetchLanguages.mockResolvedValue(['Python', 'CSharp']);
        fetchDifficulties.mockResolvedValue(['Easy', 'Hard']);
        fetchTopics.mockResolvedValue(['Loops', 'OOP']);
        fetchLeaderboard.mockResolvedValue(rows);
    });

    it('loads the Python / Easy / typing speed board first', async () => {
        await renderPanel();

        expect(lastLeaderboardQuery()).toEqual({
            sortBy: 'TypingSpeed',
            language: 'Python',
            difficulty: 'Easy',
            topic: null
        });
        expect(fetchTopics).toHaveBeenCalledWith('Python');
    });

    it('shows each result with rounded values', async () => {
        await renderPanel();

        const [, first, second] = screen.getAllByRole('row');
        expect(within(first).getByText('ana')).toBeInTheDocument();
        expect(within(first).getByText('91.3')).toBeInTheDocument();
        expect(within(first).getByText('98.4%')).toBeInTheDocument();
        expect(first.querySelector('.rank-badge.rank-1')).not.toBeNull();
        // Ranks below 3 get no medal badge.
        expect(second.querySelector('.rank-other')).toHaveTextContent('4');
    });

    it('says when nobody is ranked yet', async () => {
        fetchLeaderboard.mockResolvedValue([]);

        render(<LeaderboardPanel />);

        expect(
            await screen.findByText('No ranked results for these filters yet.')
        ).toBeInTheDocument();
    });

    it('shows the error when the leaderboard cannot be loaded', async () => {
        fetchLeaderboard.mockRejectedValue(new Error('Unable to reach server. Try again later.'));

        render(<LeaderboardPanel />);

        expect(await screen.findByRole('alert')).toHaveTextContent(
            'Unable to reach server. Try again later.'
        );
        expect(screen.queryByRole('table')).not.toBeInTheDocument();
    });

    it('sorts by accuracy', async () => {
        await renderPanel();

        fireEvent.click(screen.getByRole('button', { name: 'Accuracy' }));

        await waitFor(() => expect(lastLeaderboardQuery().sortBy).toBe('Accuracy'));
    });

    it('switches language with readable names and resets the topic', async () => {
        await renderPanel();
        fireEvent.click(await screen.findByRole('button', { name: 'Loops' }));
        await waitFor(() => expect(lastLeaderboardQuery().topic).toBe('Loops'));

        fireEvent.click(screen.getByRole('button', { name: 'C#' }));

        await waitFor(() =>
            expect(lastLeaderboardQuery()).toMatchObject({ language: 'CSharp', topic: null })
        );
        expect(fetchTopics).toHaveBeenLastCalledWith('CSharp');
    });

    it('filters by difficulty and goes back to all topics', async () => {
        await renderPanel();

        fireEvent.click(await screen.findByRole('button', { name: 'Hard' }));
        await waitFor(() => expect(lastLeaderboardQuery().difficulty).toBe('Hard'));

        fireEvent.click(screen.getByRole('button', { name: 'OOP' }));
        await waitFor(() => expect(lastLeaderboardQuery().topic).toBe('OOP'));

        fireEvent.click(screen.getByRole('button', { name: 'All Topics' }));
        await waitFor(() => expect(lastLeaderboardQuery().topic).toBeNull());
    });

    it('does not reload when the selected filter is clicked again', async () => {
        await renderPanel();
        const callsBefore = fetchLeaderboard.mock.calls.length;

        fireEvent.click(screen.getByRole('button', { name: 'Typing Speed' }));
        fireEvent.click(screen.getByRole('button', { name: 'Python' }));

        expect(fetchLeaderboard).toHaveBeenCalledTimes(callsBefore);
    });

    it('reloads the same board on refresh', async () => {
        await renderPanel();
        const callsBefore = fetchLeaderboard.mock.calls.length;

        fireEvent.click(screen.getByRole('button', { name: 'Refresh leaderboard' }));

        await waitFor(() => expect(fetchLeaderboard).toHaveBeenCalledTimes(callsBefore + 1));
        expect(lastLeaderboardQuery().language).toBe('Python');
    });

    it('keeps built-in filter options when they cannot be loaded', async () => {
        fetchLanguages.mockRejectedValue(new Error('offline'));
        fetchTopics.mockRejectedValue(new Error('offline'));

        await renderPanel();

        expect(screen.getByRole('button', { name: 'C++' })).toBeInTheDocument();
        expect(screen.getByRole('button', { name: 'Medium' })).toBeInTheDocument();
        expect(screen.queryByRole('button', { name: 'All Topics' })).not.toBeInTheDocument();
    });

    it('lets you click a player name to open their profile', async () => {
        const onSelectPlayer = vi.fn();
        render(<LeaderboardPanel onSelectPlayer={onSelectPlayer} />);
        await screen.findByRole('table');

        fireEvent.click(screen.getByRole('button', { name: 'ana' }));

        expect(onSelectPlayer).toHaveBeenCalledWith('u1', 'ana');
    });
});
