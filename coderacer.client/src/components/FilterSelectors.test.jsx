import { fireEvent, render, screen } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import DifficultySelector from './DifficultySelector';
import LanguageSelector from './LanguageSelector';
import TopicSelector from './TopicSelector';
import { fetchDifficulties, fetchLanguages, fetchTopics } from '../api/codeSnippetsApi';

vi.mock('../api/codeSnippetsApi', () => ({
    fetchLanguages: vi.fn(),
    fetchDifficulties: vi.fn(),
    fetchTopics: vi.fn()
}));

describe('LanguageSelector', () => {
    beforeEach(() => {
        fetchLanguages.mockReset();
    });

    it('shows readable names and marks the selected language', async () => {
        fetchLanguages.mockResolvedValue(['CSharp', 'Cpp', 'Python']);

        render(<LanguageSelector selectedLanguage="Cpp" onLanguageSelected={vi.fn()} />);

        expect(await screen.findByRole('button', { name: 'C#' })).toHaveAttribute(
            'aria-pressed',
            'false'
        );
        expect(screen.getByRole('button', { name: 'C++' })).toHaveAttribute('aria-pressed', 'true');
    });

    it('reports the enum name of the clicked language', async () => {
        fetchLanguages.mockResolvedValue(['CSharp']);
        const onLanguageSelected = vi.fn();

        render(
            <LanguageSelector selectedLanguage={null} onLanguageSelected={onLanguageSelected} />
        );
        fireEvent.click(await screen.findByRole('button', { name: 'C#' }));

        expect(onLanguageSelected).toHaveBeenCalledWith('CSharp');
    });

    it('shows an error when the languages cannot be loaded', async () => {
        fetchLanguages.mockRejectedValue(new Error('Failed to load languages'));

        render(<LanguageSelector selectedLanguage={null} onLanguageSelected={vi.fn()} />);

        expect(await screen.findByText('Failed to load languages')).toBeInTheDocument();
    });
});

describe('DifficultySelector', () => {
    beforeEach(() => {
        fetchDifficulties.mockReset();
    });

    it('offers "Any" plus each difficulty', async () => {
        fetchDifficulties.mockResolvedValue(['Easy', 'Medium', 'Hard']);
        const onDifficultySelected = vi.fn();

        render(
            <DifficultySelector
                selectedDifficulty={null}
                onDifficultySelected={onDifficultySelected}
            />
        );

        expect(await screen.findByRole('button', { name: 'Hard' })).toBeInTheDocument();
        expect(screen.getByRole('button', { name: 'Any' })).toHaveAttribute('aria-pressed', 'true');

        fireEvent.click(screen.getByRole('button', { name: 'Medium' }));
        expect(onDifficultySelected).toHaveBeenCalledWith('Medium');

        fireEvent.click(screen.getByRole('button', { name: 'Any' }));
        expect(onDifficultySelected).toHaveBeenLastCalledWith(null);
    });

    it('shows an error when the difficulties cannot be loaded', async () => {
        fetchDifficulties.mockRejectedValue(new Error('Failed to load difficulties'));

        render(<DifficultySelector selectedDifficulty={null} onDifficultySelected={vi.fn()} />);

        expect(await screen.findByText('Failed to load difficulties')).toBeInTheDocument();
    });
});

describe('TopicSelector', () => {
    beforeEach(() => {
        fetchTopics.mockReset();
    });

    it('loads the topics for the selected language', async () => {
        fetchTopics.mockResolvedValue(['Loops', 'OOP']);

        render(
            <TopicSelector
                selectedLanguage="Python"
                selectedTopic="OOP"
                onTopicSelected={vi.fn()}
            />
        );

        expect(await screen.findByRole('button', { name: 'OOP' })).toHaveAttribute(
            'aria-pressed',
            'true'
        );
        expect(fetchTopics).toHaveBeenCalledWith('Python');
    });

    it('loads the topics again when the language changes', async () => {
        fetchTopics.mockResolvedValueOnce(['Loops']).mockResolvedValueOnce(['Pointers']);

        const { rerender } = render(
            <TopicSelector
                selectedLanguage="Python"
                selectedTopic={null}
                onTopicSelected={vi.fn()}
            />
        );
        await screen.findByRole('button', { name: 'Loops' });

        rerender(
            <TopicSelector selectedLanguage="Cpp" selectedTopic={null} onTopicSelected={vi.fn()} />
        );

        expect(await screen.findByRole('button', { name: 'Pointers' })).toBeInTheDocument();
        expect(screen.queryByRole('button', { name: 'Loops' })).not.toBeInTheDocument();
    });

    it('shows an error when the topics cannot be loaded', async () => {
        fetchTopics.mockRejectedValue(new Error('Failed to load topics'));

        render(
            <TopicSelector
                selectedLanguage="Python"
                selectedTopic={null}
                onTopicSelected={vi.fn()}
            />
        );

        expect(await screen.findByText('Failed to load topics')).toBeInTheDocument();
    });
});
