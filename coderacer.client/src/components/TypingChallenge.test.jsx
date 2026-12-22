import { act, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import TypingChallenge from './TypingChallenge';
import { fetchCodeSnippet } from '../api/codeSnippetsApi';
import { updateProgress } from '../api/raceHubApi';
import { saveRaceResult } from '../api/raceResultsApi';

// These tests use the real useTypingChallenge and useSaveRaceResult hooks and only
// mock the network, so they check the whole challenge flow the player goes through.
// They describe today's behaviour on purpose: the SOLID refactor of this component
// must keep them passing.

vi.mock('../api/codeSnippetsApi', () => ({ fetchCodeSnippet: vi.fn() }));
vi.mock('../api/raceHubApi', () => ({ updateProgress: vi.fn() }));
vi.mock('../api/raceResultsApi', () => ({ saveRaceResult: vi.fn() }));

const snippet = { id: 'snippet-1', codeText: 'abcde' };

// Lets resolved promises (fetch results, saves) update the component.
async function flush() {
    await act(async () => {});
}

function input() {
    return screen.getByPlaceholderText('Start typing here...');
}

function codeDisplay() {
    return document.querySelector('.code-display');
}

function typeValue(value) {
    fireEvent.change(input(), { target: { value } });
}

// Types `text` one character at a time, waiting `msBetween` between characters.
function typeSlowly(text, msBetween, from = '') {
    let value = from;
    for (const character of text) {
        value += character;
        typeValue(value);
        act(() => {
            vi.advanceTimersByTime(msBetween);
        });
    }
}

// Typing the first character starts the clock; finishing 6 seconds later
// makes 5 correct characters = 1 word in 0.1 minutes = 10 WPM.
function finishInSixSeconds(text = snippet.codeText) {
    typeValue(text[0]);
    act(() => {
        vi.advanceTimersByTime(6000);
    });
    typeValue(text);
}

function renderChallenge(props = {}) {
    const handlers = {
        onExit: vi.fn(),
        onNextSnippet: vi.fn(),
        onLeaveMultiplayer: vi.fn(),
        onSessionExpired: vi.fn(),
        onResultSaved: vi.fn()
    };

    const view = render(<TypingChallenge language="Python" token="jwt" {...handlers} {...props} />);

    return { ...view, ...handlers };
}

describe('TypingChallenge (single player)', () => {
    beforeEach(() => {
        vi.useFakeTimers();
        fetchCodeSnippet.mockReset();
        saveRaceResult.mockReset();
        saveRaceResult.mockResolvedValue({ id: 'result-1' });
    });

    afterEach(() => {
        vi.useRealTimers();
    });

    it('loads a snippet for the chosen filters and shows it', async () => {
        fetchCodeSnippet.mockResolvedValue(snippet);

        renderChallenge({ difficulty: 'Easy', topic: 'Loops' });

        expect(screen.getByText('Loading challenge...')).toBeInTheDocument();
        await flush();

        expect(fetchCodeSnippet).toHaveBeenCalledWith('Python', 'Easy', 'Loops');
        expect(codeDisplay()).toHaveTextContent('abcde');
        expect(screen.getByText('0%')).toBeInTheDocument();
    });

    it('shows the loading error with a way back', async () => {
        fetchCodeSnippet.mockRejectedValue(new Error('No code snippets available'));

        const { onExit } = renderChallenge();
        await flush();

        expect(screen.getByText('No code snippets available')).toBeInTheDocument();
        fireEvent.click(screen.getByRole('button', { name: 'Back to Lobby' }));
        expect(onExit).toHaveBeenCalledTimes(1);
    });

    it('uses a snippet passed in without fetching one and focuses the input without scrolling', () => {
        const focusSpy = vi.spyOn(HTMLTextAreaElement.prototype, 'focus');
        document.documentElement.scrollTop = 200;

        renderChallenge({ codeSnippet: snippet });

        expect(fetchCodeSnippet).not.toHaveBeenCalled();
        expect(codeDisplay()).toHaveTextContent('abcde');
        expect(input()).toHaveFocus();
        expect(focusSpy).toHaveBeenCalledWith({ preventScroll: true });
        expect(document.documentElement.scrollTop).toBe(0);
        focusSpy.mockRestore();
    });

    it('shows progress and warns about a wrong character', () => {
        renderChallenge({ codeSnippet: snippet });

        typeValue('ab');
        expect(screen.getByText('40%')).toBeInTheDocument();
        expect(screen.queryByText(/Incorrect character/)).not.toBeInTheDocument();

        typeValue('abx');
        expect(screen.getByText(/Incorrect character/)).toBeInTheDocument();
        expect(input()).toHaveAttribute('aria-invalid', 'true');
        expect(document.querySelector('.inline-code-editor')).toHaveClass('is-error');
    });

    it('blocks pasting into the input', () => {
        renderChallenge({ codeSnippet: snippet });

        // fireEvent returns false when the handler called preventDefault().
        expect(fireEvent.paste(input())).toBe(false);
    });

    it('shows the results and saves them to the account when finished', async () => {
        const { onResultSaved } = renderChallenge({ codeSnippet: snippet });

        finishInSixSeconds();
        expect(screen.getByRole('heading', { name: 'Race Complete' })).toBeInTheDocument();
        await flush();

        expect(saveRaceResult).toHaveBeenCalledWith('jwt', {
            codeSnippetId: 'snippet-1',
            completionTime: expect.stringMatching(/^00:00:06/),
            typingSpeed: 10,
            accuracy: 100,
            mistakes: 0
        });
        expect(screen.getByRole('status')).toHaveTextContent('Result saved to your account.');
        expect(onResultSaved).toHaveBeenCalledTimes(1);
    });

    it('counts a corrected mistake in the saved accuracy', async () => {
        renderChallenge({ codeSnippet: snippet });

        typeValue('a');
        typeValue('ax');
        typeValue('a');
        typeSlowly('bcde', 100, 'a');
        await flush();

        // 6 keystrokes with 1 mistake = 83% accuracy.
        expect(saveRaceResult.mock.calls[0][1]).toMatchObject({ mistakes: 1, accuracy: 83 });
    });

    it('goes back to the lobby from the results screen', async () => {
        const { onExit } = renderChallenge({ codeSnippet: snippet });

        finishInSixSeconds();
        await flush();
        fireEvent.click(screen.getByRole('button', { name: 'Back to Lobby' }));

        expect(onExit).toHaveBeenCalledTimes(1);
    });

    it('offers a way back to the lobby while typing', () => {
        const { onExit } = renderChallenge({ codeSnippet: snippet });

        fireEvent.click(screen.getByRole('button', { name: 'Back to Lobby' }));

        expect(onExit).toHaveBeenCalledTimes(1);
    });

    it('auto-scrolls a tall code snippet to follow the line being typed', () => {
        const lines = Array.from({ length: 20 }, (_, i) => `line${i + 1}`);
        const tallSnippet = { id: 'tall-1', codeText: lines.join('\n') };

        renderChallenge({ codeSnippet: tallSnippet });

        const display = document.querySelector('.code-display');
        Object.defineProperty(display, 'scrollHeight', { value: 600, configurable: true });
        Object.defineProperty(display, 'clientHeight', { value: 200, configurable: true });

        expect(display.scrollTop).toBe(0);

        // Type through the first 10 lines so the active line moves past the top third.
        typeValue(`${lines.slice(0, 10).join('\n')}\n`);

        expect(display.scrollTop).toBeGreaterThan(0);
        expect(display.scrollTop).toBeLessThanOrEqual(400);
    });

    it('uses the measured character position so wrapped lines scroll accurately', () => {
        const longSingleLine = 'a'.repeat(200);
        renderChallenge({ codeSnippet: { id: 'wrap-1', codeText: longSingleLine } });

        const display = document.querySelector('.code-display');
        Object.defineProperty(display, 'scrollHeight', { value: 500, configurable: true });
        Object.defineProperty(display, 'clientHeight', { value: 200, configurable: true });

        const displayRectSpy = vi.spyOn(display, 'getBoundingClientRect').mockReturnValue({
            top: 100,
            height: 200
        });
        const originalGetBoundingClientRect = Range.prototype.getBoundingClientRect;
        Range.prototype.getBoundingClientRect = vi.fn().mockReturnValue({
            top: 340,
            height: 28
        });

        try {
            // Even with zero newlines, a wrapped character at visual offset 240px scrolls to 240 - 60 = 180px.
            typeValue('a'.repeat(120));
            expect(display.scrollTop).toBe(180);
        } finally {
            displayRectSpy.mockRestore();
            if (originalGetBoundingClientRect) {
                Range.prototype.getBoundingClientRect = originalGetBoundingClientRect;
            } else {
                delete Range.prototype.getBoundingClientRect;
            }
        }
    });
});

describe('TypingChallenge (imported code)', () => {
    beforeEach(() => {
        vi.useFakeTimers();
        fetchCodeSnippet.mockReset();
        saveRaceResult.mockReset();
    });

    afterEach(() => {
        vi.useRealTimers();
    });

    it('does not save results for imported code', async () => {
        renderChallenge({ importedSnippet: { code: 'abcde' }, hasNextSnippet: false });

        finishInSixSeconds();
        await flush();

        expect(fetchCodeSnippet).not.toHaveBeenCalled();
        expect(saveRaceResult).not.toHaveBeenCalled();
        expect(screen.getByRole('status')).toHaveTextContent(
            'Results for imported code are not saved yet.'
        );
    });

    it('moves to the next imported snippet and starts fresh', async () => {
        const { onNextSnippet, rerender, onExit } = renderChallenge({
            importedSnippet: { code: 'abcde' },
            hasNextSnippet: true
        });

        finishInSixSeconds();
        await flush();
        fireEvent.click(screen.getByRole('button', { name: 'Next Snippet' }));
        expect(onNextSnippet).toHaveBeenCalledTimes(1);

        rerender(
            <TypingChallenge
                language="Python"
                importedSnippet={{ code: 'xyz' }}
                hasNextSnippet={false}
                onNextSnippet={onNextSnippet}
                onExit={onExit}
            />
        );

        expect(codeDisplay()).toHaveTextContent('xyz');
        expect(input()).toHaveValue('');
        expect(input()).toHaveFocus();
    });

    it('does not reset scroll or re-focus on every keystroke for imported snippets', () => {
        renderChallenge({ importedSnippet: { code: 'abcde' }, hasNextSnippet: false });

        document.documentElement.scrollTop = 120;
        input().blur();

        typeValue('a');
        act(() => {
            vi.advanceTimersByTime(200);
        });
        typeValue('ab');

        expect(document.documentElement.scrollTop).toBe(120);
        expect(input()).not.toHaveFocus();
    });
});

describe('TypingChallenge (multiplayer)', () => {
    const raceConnection = { connectionId: 'me' };
    const players = [
        { connectionId: 'me', userName: 'ana', progressPercentage: 0, wpm: 0, isFinished: false },
        { connectionId: 'c2', userName: 'ben', progressPercentage: 0, wpm: 0, isFinished: false }
    ];

    function renderRace(props = {}) {
        return renderChallenge({
            multiplayerSnippet: snippet,
            multiplayerPlayers: players,
            raceConnection,
            playerProgress: {},
            ...props
        });
    }

    beforeEach(() => {
        vi.useFakeTimers();
        updateProgress.mockReset();
        updateProgress.mockResolvedValue(undefined);
        saveRaceResult.mockReset();
        saveRaceResult.mockResolvedValue({ id: 'result-1' });
    });

    afterEach(() => {
        vi.useRealTimers();
    });

    it('shows every player lane, ordered by progress', () => {
        renderRace({
            playerProgress: {
                c2: { connectionId: 'c2', progressPercentage: 60, wpm: 48.6, isFinished: false }
            }
        });

        const lanes = document.querySelectorAll('.multiplayer-player');
        expect(lanes[0]).toHaveTextContent('ben');
        expect(lanes[0]).toHaveTextContent('60% · 49 WPM');
        expect(lanes[1]).toHaveTextContent('ana');
    });

    it('sends progress at most every 150 ms while typing', () => {
        renderRace();

        typeValue('a');
        typeValue('ab');
        typeValue('abc');
        expect(updateProgress).not.toHaveBeenCalled();

        act(() => {
            vi.advanceTimersByTime(150);
        });

        expect(updateProgress).toHaveBeenCalledTimes(1);
        expect(updateProgress).toHaveBeenCalledWith(raceConnection, 'abc');
    });

    it('sends the finished text right away', () => {
        renderRace();

        typeValue('a');
        typeValue('abcde');

        expect(updateProgress).toHaveBeenCalledWith(raceConnection, 'abcde');

        // The pending throttled update was dropped, so nothing else is sent.
        act(() => {
            vi.advanceTimersByTime(500);
        });
        expect(updateProgress).toHaveBeenCalledTimes(1);
    });

    it('waits for the server to confirm the finish, then saves the server WPM', async () => {
        const { rerender, ...handlers } = renderRace();

        finishInSixSeconds();
        await flush();
        expect(saveRaceResult).not.toHaveBeenCalled();
        expect(screen.getByText('Waiting for other players to finish...')).toBeInTheDocument();

        rerender(
            <TypingChallenge
                language="Python"
                token="jwt"
                {...handlers}
                multiplayerSnippet={snippet}
                multiplayerPlayers={players}
                raceConnection={raceConnection}
                playerProgress={{
                    me: { connectionId: 'me', progressPercentage: 100, wpm: 11.6, isFinished: true }
                }}
            />
        );
        await flush();

        expect(saveRaceResult).toHaveBeenCalledTimes(1);
        expect(saveRaceResult.mock.calls[0][1].typingSpeed).toBe(12);
    });

    it('saves its own WPM if the server has not confirmed after 2 seconds', async () => {
        renderRace();

        finishInSixSeconds();
        act(() => {
            vi.advanceTimersByTime(1999);
        });
        await flush();
        expect(saveRaceResult).not.toHaveBeenCalled();

        act(() => {
            vi.advanceTimersByTime(1);
        });
        await flush();

        expect(saveRaceResult).toHaveBeenCalledTimes(1);
        expect(saveRaceResult.mock.calls[0][1].typingSpeed).toBe(10);
    });

    it('shows the final standings with positions once everyone finished', async () => {
        renderRace({
            multiplayerFinishedLobby: {
                id: 'ABC123',
                players: [
                    {
                        connectionId: 'c2',
                        userName: 'ben',
                        progressPercentage: 100,
                        wpm: 30,
                        isFinished: true,
                        finishedAt: '2026-12-17T10:00:05Z'
                    },
                    {
                        connectionId: 'me',
                        userName: 'ana',
                        progressPercentage: 100,
                        wpm: 25,
                        isFinished: true,
                        finishedAt: '2026-12-17T10:00:09Z'
                    }
                ]
            }
        });
        finishInSixSeconds();
        await flush();

        expect(screen.getByRole('heading', { name: 'Final Standings' })).toBeInTheDocument();
        // The server's final figures are used and saved: the race is over, so no fallback wait.
        expect(saveRaceResult).toHaveBeenCalledTimes(1);
        expect(saveRaceResult.mock.calls[0][1].typingSpeed).toBe(25);
        const lanes = document.querySelectorAll('.multiplayer-player');
        expect(lanes[0]).toHaveTextContent('1. ben');
        expect(lanes[1]).toHaveTextContent('2. ana');
        expect(screen.getByRole('button', { name: 'Back to Lobby' })).toBeInTheDocument();
    });

    it('lets the player leave during and after the race', async () => {
        const { onLeaveMultiplayer } = renderRace({ multiplayerError: 'Connection lost' });

        expect(screen.getByText('Connection lost')).toBeInTheDocument();
        fireEvent.click(screen.getByRole('button', { name: 'Leave Race' }));

        finishInSixSeconds();
        await flush();
        fireEvent.click(screen.getByRole('button', { name: 'Leave Lobby' }));

        expect(onLeaveMultiplayer).toHaveBeenCalledTimes(2);
    });

    it('ignores a failed progress update', async () => {
        // A rejected update must be handled (caught), not left to crash or log an unhandled
        // rejection, and the race must carry on.
        const failedUpdate = Promise.reject(new Error('Connection lost'));
        const handleFailure = vi.spyOn(failedUpdate, 'catch');
        updateProgress.mockReturnValue(failedUpdate);
        renderRace();

        typeValue('abcde');
        await flush();

        expect(updateProgress).toHaveBeenCalledWith(raceConnection, 'abcde');
        expect(handleFailure).toHaveBeenCalledTimes(1);
        expect(screen.getByRole('heading', { name: 'Race Complete' })).toBeInTheDocument();
    });

    it('lets the player return to the lobby while typing imported code', () => {
        const { onExit } = renderChallenge({
            importedSnippet: { code: 'abcde' },
            hasNextSnippet: true
        });

        const backToLobby = screen.getByRole('button', { name: 'Back to Lobby' });

        expect(backToLobby).toBeInTheDocument();

        fireEvent.click(backToLobby);

        expect(onExit).toHaveBeenCalledTimes(1);
    });

    it('offers next snippet and back to lobby after finishing imported code', async () => {
        const { onExit } = renderChallenge({
            importedSnippet: { code: 'abcde' },
            hasNextSnippet: true
        });

        finishInSixSeconds();
        await flush();

        expect(screen.getByRole('button', { name: 'Next Snippet' })).toBeInTheDocument();
        expect(screen.getByRole('button', { name: 'Back to Lobby' })).toBeInTheDocument();

        fireEvent.click(screen.getByRole('button', { name: 'Back to Lobby' }));

        expect(onExit).toHaveBeenCalledTimes(1);
    });
});
