import { useState } from 'react';
import '../styles/InlineCodeEditor.css';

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
            typingInputRef.current?.focus({ preventScroll: true });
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
                className={`inline-code-input typing-input${!isCorrectSoFar ? ' typing-input-error' : ''}`}
                aria-label="Code typing input"
                placeholder="Start typing here..."
                value={typedText}
                onChange={onChange}
                onPaste={event => event.preventDefault()}
                onFocus={() => setIsFocused(true)}
                onBlur={() => setIsFocused(false)}
                disabled={isCompleted}
                spellCheck={false}
                autoCorrect="off"
                autoCapitalize="off"
                autoComplete="off"
            />

            <pre ref={codeDisplayRef} className="code-display inline-code-display">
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
