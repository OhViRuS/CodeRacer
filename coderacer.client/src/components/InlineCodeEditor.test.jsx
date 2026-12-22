import { createRef, useState } from 'react';
import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import InlineCodeEditor from './InlineCodeEditor';

function renderEditor(overrides = {}) {
    const props = {
        text: 'let x = 1;',
        typedText: '',
        correctCharacters: 0,
        isCorrectSoFar: true,
        isCompleted: false,
        codeDisplayRef: createRef(),
        typingInputRef: createRef(),
        onChange: vi.fn(),
        ...overrides
    };

    const view = render(<InlineCodeEditor {...props} />);
    return { ...view, props };
}

describe('InlineCodeEditor', () => {
    it('renders the full snippet as ghost text with the first character highlighted as current', () => {
        const { container } = renderEditor({ text: 'abcde' });

        const display = container.querySelector('.code-display');
        const textarea = screen.getByLabelText('Code typing input');
        expect(display).toHaveTextContent('abcde');
        expect(display.id).toBeTruthy();
        expect(textarea).toHaveAttribute('aria-describedby', display.id);
        expect(textarea).toHaveClass('inline-code-input');
        expect(textarea).not.toHaveClass('typing-input');
        expect(container.querySelector('.code-char-correct')).toBeNull();
        expect(container.querySelector('.code-char-wrong')).toBeNull();
        expect(container.querySelector('.code-char-extra')).toBeNull();
        expect(container.querySelector('.code-char-current')).toHaveTextContent('a');
        expect(container.querySelector('.code-char-remaining')).toHaveTextContent('bcde');
        expect(screen.getByText('Click code to focus and type')).toBeInTheDocument();
    });

    it('renders correctly typed characters separately from the current and remaining characters', () => {
        const { container } = renderEditor({
            text: 'abcde',
            typedText: 'ab',
            correctCharacters: 2,
            isCorrectSoFar: true
        });

        expect(container.querySelector('.code-char-correct')).toHaveTextContent('ab');
        expect(container.querySelector('.code-char-current')).toHaveTextContent('c');
        expect(container.querySelector('.code-char-remaining')).toHaveTextContent('de');
        expect(container.querySelector('.inline-code-editor')).not.toHaveClass('is-error');
    });

    it('highlights mismatched expected characters and adds error classes when a mistake is made', () => {
        const { container } = renderEditor({
            text: 'abcde',
            typedText: 'abx',
            correctCharacters: 2,
            isCorrectSoFar: false
        });

        expect(container.querySelector('.code-char-correct')).toHaveTextContent('ab');
        expect(container.querySelector('.code-char-wrong')).toHaveTextContent('c');
        expect(container.querySelector('.code-char-current')).toHaveTextContent('d');
        expect(container.querySelector('.code-char-remaining')).toHaveTextContent('e');
        expect(container.querySelector('.inline-code-editor')).toHaveClass('is-error');
        const textarea = screen.getByLabelText('Code typing input');
        expect(textarea).toHaveAttribute('aria-invalid', 'true');
        expect(textarea).not.toHaveClass('typing-input-error');
    });

    it('shows extra typed characters and an end caret when input exceeds the snippet length', () => {
        const { container } = renderEditor({
            text: 'abc',
            typedText: 'abxyz',
            correctCharacters: 2,
            isCorrectSoFar: false
        });

        expect(container.querySelector('.code-char-correct')).toHaveTextContent('ab');
        expect(container.querySelector('.code-char-wrong')).toHaveTextContent('c');
        expect(container.querySelector('.code-char-extra')).toHaveTextContent('yz');
        expect(container.querySelector('.code-char-current')).toBeNull();
        expect(container.querySelector('.code-char-remaining')).toBeNull();
        expect(container.querySelector('.code-caret-end')).toBeInTheDocument();
    });

    it('marks a newline current character with the newline indicator class', () => {
        const { container } = renderEditor({
            text: 'a\nb',
            typedText: 'a',
            correctCharacters: 1,
            isCorrectSoFar: true
        });

        const current = container.querySelector('.code-char-current');
        expect(current).toHaveClass('code-char-newline');
        expect(current.textContent).toBe('\n');
    });

    it('focuses the hidden textarea when the editor is clicked and toggles the focus hint', () => {
        const { container } = renderEditor();
        const editor = container.querySelector('.inline-code-editor');
        const textarea = screen.getByLabelText('Code typing input');

        expect(screen.getByText('Click code to focus and type')).toBeInTheDocument();

        fireEvent.click(editor);
        expect(textarea).toHaveFocus();
        expect(editor).toHaveClass('is-focused');
        expect(screen.queryByText('Click code to focus and type')).not.toBeInTheDocument();

        fireEvent.blur(textarea);
        expect(editor).not.toHaveClass('is-focused');
        expect(screen.getByText('Click code to focus and type')).toBeInTheDocument();
    });

    it('disables input, hides the focus hint, and skips focusing on click when completed', () => {
        const { container } = renderEditor({
            text: 'abc',
            typedText: 'abc',
            correctCharacters: 3,
            isCompleted: true
        });

        const editor = container.querySelector('.inline-code-editor');
        const textarea = screen.getByLabelText('Code typing input');

        expect(textarea).toBeDisabled();
        expect(screen.queryByText('Click code to focus and type')).not.toBeInTheDocument();
        expect(container.querySelector('.code-caret-end')).toBeInTheDocument();

        fireEvent.click(editor);
        expect(textarea).not.toHaveFocus();
    });

    it('forwards typing changes and blocks paste events', () => {
        const { props } = renderEditor();
        const textarea = screen.getByLabelText('Code typing input');

        fireEvent.change(textarea, { target: { value: 'l' } });
        expect(props.onChange).toHaveBeenCalledTimes(1);

        const pasteAllowed = fireEvent.paste(textarea, {
            clipboardData: { getData: () => 'let x = 1;' }
        });
        expect(pasteAllowed).toBe(false);
    });

    it('blocks caret navigation keys and keeps the caret pinned to the end', () => {
        renderEditor({ text: 'abcdef', typedText: 'abc', correctCharacters: 3 });
        const textarea = screen.getByLabelText('Code typing input');

        textarea.setSelectionRange(1, 1);
        expect(fireEvent.keyDown(textarea, { key: 'ArrowLeft' })).toBe(false);
        expect(textarea.selectionStart).toBe(3);
        expect(textarea.selectionEnd).toBe(3);

        textarea.setSelectionRange(0, 2);
        expect(fireEvent.keyDown(textarea, { key: 'Home' })).toBe(false);
        expect(textarea.selectionStart).toBe(3);
        expect(textarea.selectionEnd).toBe(3);

        expect(fireEvent.keyDown(textarea, { key: 'End' })).toBe(false);
        expect(fireEvent.keyDown(textarea, { key: 'a' })).toBe(true);
    });

    it('moves the caret back to the end on select, focus, click, and change', () => {
        const { container } = renderEditor({
            text: 'abcdef',
            typedText: 'abcd',
            correctCharacters: 4
        });
        const editor = container.querySelector('.inline-code-editor');
        const textarea = screen.getByLabelText('Code typing input');

        textarea.setSelectionRange(1, 3);
        fireEvent.select(textarea);
        expect(textarea.selectionStart).toBe(4);
        expect(textarea.selectionEnd).toBe(4);

        textarea.setSelectionRange(0, 0);
        fireEvent.focus(textarea);
        expect(textarea.selectionStart).toBe(4);
        expect(textarea.selectionEnd).toBe(4);

        textarea.setSelectionRange(2, 2);
        fireEvent.click(editor);
        expect(textarea.selectionStart).toBe(4);
        expect(textarea.selectionEnd).toBe(4);
    });

    it('keeps the caret at the end after a change event', () => {
        function ControlledEditor() {
            const [typedText, setTypedText] = useState('abcd');
            return (
                <InlineCodeEditor
                    text="abcdef"
                    typedText={typedText}
                    correctCharacters={typedText.length}
                    isCorrectSoFar={true}
                    isCompleted={false}
                    codeDisplayRef={createRef()}
                    typingInputRef={createRef()}
                    onChange={event => setTypedText(event.target.value)}
                />
            );
        }

        render(<ControlledEditor />);
        const textarea = screen.getByLabelText('Code typing input');

        textarea.setSelectionRange(1, 1);
        fireEvent.change(textarea, {
            target: { value: 'abcde', selectionStart: 2, selectionEnd: 2 }
        });
        expect(textarea.selectionStart).toBe(5);
        expect(textarea.selectionEnd).toBe(5);
    });

    it('skips caret pinning during IME composition', () => {
        function ControlledEditor() {
            const [typedText, setTypedText] = useState('abcd');
            return (
                <InlineCodeEditor
                    text="abcdef"
                    typedText={typedText}
                    correctCharacters={typedText.length}
                    isCorrectSoFar={true}
                    isCompleted={false}
                    codeDisplayRef={createRef()}
                    typingInputRef={createRef()}
                    onChange={event => setTypedText(event.target.value)}
                />
            );
        }

        render(<ControlledEditor />);
        const textarea = screen.getByLabelText('Code typing input');

        textarea.setSelectionRange(1, 1);
        const keyDownEvent = new KeyboardEvent('keydown', {
            key: 'ArrowLeft',
            bubbles: true,
            cancelable: true,
            isComposing: true
        });
        expect(fireEvent(textarea, keyDownEvent)).toBe(true);
        expect(textarea.selectionStart).toBe(1);

        const selectEvent = new Event('select', { bubbles: true });
        Object.defineProperty(selectEvent, 'isComposing', { value: true });
        fireEvent(textarea, selectEvent);
        expect(textarea.selectionStart).toBe(1);

        const changeEvent = new InputEvent('input', {
            bubbles: true,
            isComposing: true
        });
        const descriptor = Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype, 'value');
        descriptor.set.call(textarea, 'abcde');
        textarea.setSelectionRange(2, 2);
        fireEvent(textarea, changeEvent);
        expect(textarea.selectionStart).toBe(2);
    });
});
