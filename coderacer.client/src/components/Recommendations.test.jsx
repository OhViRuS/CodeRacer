import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import Recommendations from './Recommendations';
import { fetchRecommendations } from '../api/recommendationsApi';

vi.mock('../api/recommendationsApi', () => ({
    fetchRecommendations: vi.fn()
}));

const recommendation = {
    snippetId: 'snippet-1',
    language: 'CSharp',
    difficulty: 'Easy',
    topic: 'Loops',
    category: 'Starter',
    reason: 'Great starter challenge.'
};

function renderRecommendations(token = 'test-token') {
    const onStartChallenge = vi.fn();
    const onSessionExpired = vi.fn();

    render(
        <Recommendations
            token={token}
            onStartChallenge={onStartChallenge}
            onSessionExpired={onSessionExpired}
        />
    );

    return { onStartChallenge, onSessionExpired };
}

describe('Recommendations', () => {
    beforeEach(() => {
        vi.resetAllMocks();
    });

    it('does not request or show recommendations without a token', () => {
        renderRecommendations(null);

        expect(fetchRecommendations).not.toHaveBeenCalled();
        expect(screen.queryByText('Recommended Challenges'))
            .not.toBeInTheDocument();
    });

    it('shows a loading message while fetching recommendations', () => {
        fetchRecommendations.mockReturnValue(new Promise(() => { }));

        renderRecommendations();

        expect(screen.getByText('Loading recommendations...'))
            .toBeInTheDocument();
    });

    it('shows recommendations with readable language labels', async () => {
        fetchRecommendations.mockResolvedValue([
            recommendation,
            {
                ...recommendation,
                snippetId: 'snippet-2',
                language: 'Cpp',
                category: 'LevelUp'
            }
        ]);

        renderRecommendations();

        expect(await screen.findByText('Starter'))
            .toBeInTheDocument();

        expect(screen.getByText('Level Up'))
            .toBeInTheDocument();

        expect(screen.getByText('C# · Easy · Loops'))
            .toBeInTheDocument();

        expect(screen.getByText('C++ · Easy · Loops'))
            .toBeInTheDocument();

        expect(screen.getAllByText('Great starter challenge.'))
            .toHaveLength(2);
    });

    it('shows an error and allows retrying the request', async () => {
        fetchRecommendations
            .mockRejectedValueOnce(new Error('Failed to load recommendations'))
            .mockResolvedValueOnce([recommendation]);

        renderRecommendations();

        expect(await screen.findByText('Failed to load recommendations'))
            .toBeInTheDocument();

        fireEvent.click(screen.getByRole('button', { name: 'Retry' }));

        expect(await screen.findByText('Starter'))
            .toBeInTheDocument();

        expect(fetchRecommendations).toHaveBeenCalledTimes(2);

        expect(screen.queryByText('Failed to load recommendations'))
            .not.toBeInTheDocument();
    });

    it('ends the session when the server returns 401', async () => {
        const error = Object.assign(new Error('Unauthorized'), {
            status: 401
        });

        fetchRecommendations.mockRejectedValue(error);

        const { onSessionExpired } = renderRecommendations();

        await waitFor(() => {
            expect(onSessionExpired).toHaveBeenCalledTimes(1);
        });

        expect(screen.queryByText('Recommended Challenges'))
            .not.toBeInTheDocument();
    });

    it('shows an empty state when no recommendations are available', async () => {
        fetchRecommendations.mockResolvedValue([]);

        renderRecommendations();

        expect(await screen.findByText('No recommendations available.'))
            .toBeInTheDocument();

        expect(screen.queryByRole('button', { name: 'Start Challenge' }))
            .not.toBeInTheDocument();
    });

    it('starts the challenge with the selected snippet ID', async () => {
        fetchRecommendations.mockResolvedValue([recommendation]);

        const { onStartChallenge } = renderRecommendations();

        fireEvent.click(
            await screen.findByRole('button', { name: 'Start Challenge' })
        );

        expect(onStartChallenge).toHaveBeenCalledTimes(1);
        expect(onStartChallenge).toHaveBeenCalledWith('snippet-1');
    });
});
