import { act, renderHook } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import useTypingChallenge from './useTypingChallenge';

// Types the text one character at a time, the way a textarea reports it.
function typeText(result, fromText, toText) {
    for (let length = fromText.length + 1; length <= toText.length; length++) {
        const value = toText.slice(0, length);

        act(() => {
            result.current.handleTyping({ target: { value } });
        });
    }
}

// Sets the whole textarea value at once, e.g. after a backspace.
function setValue(result, value) {
    act(() => {
        result.current.handleTyping({ target: { value } });
    });
}

function renderChallenge(codeText) {
    return renderHook(() => useTypingChallenge({ codeText })).result;
}

describe('useTypingChallenge', () => {
    afterEach(() => {
        vi.useRealTimers();
    });

    it('starts with nothing typed, full accuracy and no speed', () => {
        const result = renderChallenge('abc');

        expect(result.current.typedText).toBe('');
        expect(result.current.mistakes).toBe(0);
        expect(result.current.accuracy).toBe(100);
        expect(result.current.wpm).toBe(0);
        expect(result.current.isCompleted).toBe(false);
        expect(result.current.isCorrectSoFar).toBe(true);
    });

    it('completes with no mistakes when the snippet is typed correctly', () => {
        const result = renderChallenge('let x = 1;');

        typeText(result, '', 'let x = 1;');

        expect(result.current.isCompleted).toBe(true);
        expect(result.current.mistakes).toBe(0);
        expect(result.current.accuracy).toBe(100);
        expect(result.current.correctCharacters).toBe(10);
    });

    it('counts a wrong character as a mistake', () => {
        const result = renderChallenge('abc');

        typeText(result, '', 'abx');

        expect(result.current.mistakes).toBe(1);
        expect(result.current.isCorrectSoFar).toBe(false);
        expect(result.current.correctCharacters).toBe(2);
        expect(result.current.accuracy).toBe(67);
    });

    it('keeps the mistake after it is deleted and retyped', () => {
        const result = renderChallenge('abc');

        typeText(result, '', 'abx');
        setValue(result, 'ab');
        typeText(result, 'ab', 'abc');

        expect(result.current.isCompleted).toBe(true);
        expect(result.current.mistakes).toBe(1);
        expect(result.current.accuracy).toBe(75);
    });

    it('treats Windows line endings in the snippet as plain newlines', () => {
        const result = renderChallenge('a\r\nb');

        typeText(result, '', 'a\nb');

        expect(result.current.normalizedSnippetText).toBe('a\nb');
        expect(result.current.isCompleted).toBe(true);
        expect(result.current.mistakes).toBe(0);
    });

    it('treats Windows line endings in the typed text as plain newlines', () => {
        const result = renderChallenge('a\nb');

        setValue(result, 'a');
        setValue(result, 'a\r\nb');

        expect(result.current.typedText).toBe('a\nb');
        expect(result.current.isCompleted).toBe(true);
    });

    it('times the race from the first key and stops the clock at the end', () => {
        vi.useFakeTimers();
        vi.setSystemTime(0);

        const result = renderChallenge('hello');

        typeText(result, '', 'h');

        act(() => {
            vi.advanceTimersByTime(6000);
        });

        expect(result.current.elapsedTime).toBeCloseTo(6, 1);

        typeText(result, 'h', 'hello');

        expect(result.current.isCompleted).toBe(true);
        expect(result.current.elapsedTime).toBe(6);
        // 5 keystrokes = 1 word, in 6 seconds = 0.1 minutes
        expect(result.current.wpm).toBe(10);

        act(() => {
            vi.advanceTimersByTime(5000);
        });

        expect(result.current.elapsedTime).toBe(6);
    });

    it('resets everything back to the start', () => {
        const result = renderChallenge('abc');

        typeText(result, '', 'abx');

        act(() => {
            result.current.resetChallenge();
        });

        expect(result.current.typedText).toBe('');
        expect(result.current.mistakes).toBe(0);
        expect(result.current.accuracy).toBe(100);
        expect(result.current.elapsedTime).toBe(0);
    });

    it('ignores typing while there is no snippet yet', () => {
        const { result } = renderHook(() => useTypingChallenge(null));

        setValue(result, 'abc');

        expect(result.current.typedText).toBe('');
        expect(result.current.isCompleted).toBe(false);
    });
});
