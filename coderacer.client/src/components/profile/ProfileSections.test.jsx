import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import {
    LanguagePerformance,
    LeaderboardPlacement,
    PersonalBests,
    ProfileSummary,
    RECENT_RACES_SHOWN,
    RecentRaces
} from './ProfileSections';
import TrendChart from './TrendChart';

const statistics = {
    totalRaces: 12,
    averageTypingSpeed: 61.25,
    averageAccuracy: 96.04,
    bestTypingSpeed: 88.5,
    bestAccuracy: 100,
    bestCompletionTime: '00:00:09.5000000',
    totalMistakes: 7
};

describe('ProfileSummary', () => {
    it('shows the skill level and the rounded figures', () => {
        render(<ProfileSummary skillLevel="Advanced" statistics={statistics} />);

        expect(screen.getByText('Advanced')).toBeInTheDocument();
        expect(screen.getByText('12')).toBeInTheDocument();
        expect(screen.getByText('61.3')).toBeInTheDocument();
        expect(screen.getByText('96.0%')).toBeInTheDocument();
        expect(screen.getByText('7')).toBeInTheDocument();
    });
});

describe('LeaderboardPlacement', () => {
    it('shows the best rank and the board it is on', () => {
        render(
            <LeaderboardPlacement
                placement={{
                    rank: 2,
                    sortBy: 'Accuracy',
                    language: 'Python',
                    difficulty: 'Easy',
                    topic: null
                }}
            />
        );

        expect(screen.getByText('#2')).toBeInTheDocument();
        expect(screen.getByText('Accuracy · Python · Easy · All topics')).toBeInTheDocument();
    });

    it('explains how to get ranked', () => {
        render(<LeaderboardPlacement placement={{ rank: null }} />);

        expect(screen.getByText('Not ranked yet')).toBeInTheDocument();
        expect(
            screen.getByText('Complete a race to appear on the leaderboard.')
        ).toBeInTheDocument();
    });
});

describe('LanguagePerformance', () => {
    it('lists each language with its level and figures', () => {
        render(
            <LanguagePerformance
                languageStats={[
                    {
                        language: 'Python',
                        races: 3,
                        averageTypingSpeed: 50,
                        averageAccuracy: 92,
                        skillLevel: 'Getting started'
                    },
                    {
                        language: 'CSharp',
                        races: 1,
                        averageTypingSpeed: 40,
                        averageAccuracy: 90,
                        skillLevel: 'Getting started'
                    }
                ]}
            />
        );

        expect(screen.getByText('3 races')).toBeInTheDocument();
        expect(screen.getByText('1 race')).toBeInTheDocument();
        expect(screen.getByText('50.0 WPM')).toBeInTheDocument();
    });

    it('explains the empty state', () => {
        render(<LanguagePerformance languageStats={[]} />);

        expect(
            screen.getByText('Your language breakdown will appear after your first race.')
        ).toBeInTheDocument();
    });
});

describe('PersonalBests', () => {
    it('shows the bests and a dash when there is no race yet', () => {
        render(<PersonalBests statistics={statistics} latestRace={null} />);

        expect(screen.getByText('88.5 WPM')).toBeInTheDocument();
        expect(screen.getByText('100.0%')).toBeInTheDocument();
        expect(screen.getByText('—')).toBeInTheDocument();
    });
});

describe('RecentRaces', () => {
    it(`shows at most ${RECENT_RACES_SHOWN} races`, () => {
        const results = Array.from({ length: 8 }, (_, index) => ({
            id: `r${index}`,
            createdAt: '2026-01-01T10:00:00Z',
            typingSpeed: 50 + index,
            accuracy: 95
        }));

        render(<RecentRaces results={results} />);

        expect(document.querySelectorAll('.profile-race-row')).toHaveLength(RECENT_RACES_SHOWN);
    });

    it('explains the empty state', () => {
        render(<RecentRaces results={[]} />);

        expect(screen.getByText('Your completed races will appear here.')).toBeInTheDocument();
    });
});

describe('TrendChart', () => {
    it('needs at least two races to draw', () => {
        render(<TrendChart points={[{ date: 'd1', typingSpeed: 40, accuracy: 90 }]} />);

        expect(
            screen.getByText('Complete at least two races to see your progress chart.')
        ).toBeInTheDocument();
    });

    it('draws one point per race on each line, from left to right', () => {
        render(
            <TrendChart
                points={[
                    { date: 'd1', typingSpeed: 40, accuracy: 90 },
                    { date: 'd2', typingSpeed: 80, accuracy: 100 },
                    { date: 'd3', typingSpeed: 60, accuracy: 95 }
                ]}
            />
        );

        const chart = screen.getByRole('img', { name: 'Typing speed and accuracy trend' });
        const [speedLine] = chart.querySelectorAll('polyline');
        const speedPoints = speedLine.getAttribute('points').split(' ');

        expect(chart.querySelectorAll('circle')).toHaveLength(6);
        expect(speedPoints).toHaveLength(3);
        expect(speedPoints[0].startsWith('0,')).toBe(true);
        expect(speedPoints[2].startsWith('520,')).toBe(true);
        // The fastest race reaches the top margin of the chart.
        expect(speedPoints[1]).toBe('260,20');
    });
});
