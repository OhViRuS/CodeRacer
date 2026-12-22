import { useId, useState } from 'react';
import '../styles/InlineCodeEditor.css';

const CARET_NAVIGATION_KEYS = new Set([
    'ArrowLeft',
    'ArrowRight',
    'ArrowUp',
    'ArrowDown',
    'Home',
    'End',
    'PageUp',
    'PageDown'
]);

function moveCaretToEnd(input) {
    if (!input) {
        return;
    }

    const end = input.value.length;
    if (input.selectionStart !== end || input.selectionEnd !== end) {
        input.setSelectionRange(end, end);
    }
}

// Renders the code snippet as an inline typing template: typed characters light up in place,
// mistakes highlight right where they occur, and a caret marks the next character to press.
// A real (visually hidden) textarea captures keyboard, IME, and mobile input underneath.
function InlineCodeEditor({
    text,
    typedText,
    correctCharacters,
    isCorrectSoFar,
    isCompleted,
    codeDisplayRef,
    typingInputRef,
    onChange
}) {
    const [isFocused, setIsFocused] = useState(false);
    const codeDisplayId = useId();

    const typedLength = typedText.length;
    const correctPart = text.slice(0, correctCharacters);
    const wrongExpectedPart = !isCorrectSoFar
        ? text.slice(correctCharacters, Math.min(typedLength, text.length))
        : '';
    const extraTypedPart = typedLength > text.length ? typedText.slice(text.length) : '';

    const cursorIndex = Math.max(correctCharacters, typedLength);
    const currentChar = cursorIndex < text.length ? text[cursorIndex] : '';
    const remainingPart = cursorIndex < text.length ? text.slice(cursorIndex + 1) : '';

    function focusInput() {
        if (!isCompleted) {
            const input = typingInputRef.current;
            input?.focus({ preventScroll: true });
            moveCaretToEnd(input);
        }
    }

    function handleKeyDown(event) {
        if (event.nativeEvent?.isComposing) {
            return;
        }

        if (CARET_NAVIGATION_KEYS.has(event.key)) {
            event.preventDefault();
            moveCaretToEnd(event.currentTarget);
        }
    }

    function handleFocus(event) {
        setIsFocused(true);
        moveCaretToEnd(event.currentTarget);
    }

    function handleChange(event) {
        onChange(event);
        if (!event.nativeEvent?.isComposing) {
            moveCaretToEnd(event.currentTarget);
        }
    }

    function handleSelect(event) {
        if (!event.nativeEvent?.isComposing) {
            moveCaretToEnd(event.currentTarget);
        }
    }

    const editorClassName = [
        'inline-code-editor',
        isFocused ? 'is-focused' : '',
        !isCorrectSoFar ? 'is-error' : ''
    ]
        .filter(Boolean)
        .join(' ');

    return (
        <div className={editorClassName} onClick={focusInput}>
            <textarea
                ref={typingInputRef}
                className="inline-code-input"
                aria-label="Code typing input"
                aria-describedby={codeDisplayId}
                aria-invalid={!isCorrectSoFar}
                placeholder="Start typing here..."
                value={typedText}
                onChange={handleChange}
                onKeyDown={handleKeyDown}
                onSelect={handleSelect}
                onPaste={event => event.preventDefault()}
                onFocus={handleFocus}
                onBlur={() => setIsFocused(false)}
                disabled={isCompleted}
                spellCheck={false}
                autoCorrect="off"
                autoCapitalize="off"
                autoComplete="off"
            />

            <pre
                id={codeDisplayId}
                ref={codeDisplayRef}
                className="code-display inline-code-display"
            >
                {correctPart && <span className="code-char-correct">{correctPart}</span>}
                {wrongExpectedPart && <span className="code-char-wrong">{wrongExpectedPart}</span>}
                {extraTypedPart && <span className="code-char-extra">{extraTypedPart}</span>}
                {currentChar && (
                    <span
                        className={`code-char-current${currentChar === '\n' ? ' code-char-newline' : ''}`}
                    >
                        {currentChar}
                    </span>
                )}
                {remainingPart && <span className="code-char-remaining">{remainingPart}</span>}
                {!currentChar && <span className="code-caret-end" aria-hidden="true" />}
            </pre>

            {!isFocused && !isCompleted && (
                <div className="inline-code-focus-hint" aria-hidden="true">
                    Click code to focus and type
                </div>
            )}
        </div>
    );
}

export default InlineCodeEditor;
