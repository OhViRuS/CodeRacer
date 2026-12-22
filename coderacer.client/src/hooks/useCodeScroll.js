import { useEffect, useRef } from 'react';

export function findTextPosition(display, charIndex) {
    const walker = document.createTreeWalker(display, NodeFilter.SHOW_TEXT);
    let remaining = charIndex;
    let lastNode = null;

    while (walker.nextNode()) {
        const node = walker.currentNode;
        if (node.length === 0) {
            continue;
        }

        lastNode = node;
        if (remaining < node.length) {
            return { node, offset: remaining };
        }
        remaining -= node.length;
    }

    return lastNode ? { node: lastNode, offset: lastNode.length - 1 } : null;
}

// Measures the current character's Y offset inside the scrollable <pre>, accounting for
// pre-wrap line wrapping and inline span segments. Returns null when layout rects are unavailable.
function measureCharacterOffsetTop(display, charIndex) {
    const position = findTextPosition(display, charIndex);
    if (!position) {
        return null;
    }

    let { node: textNode, offset: index } = position;
    if (textNode.data[index] === '\n' && index > 0) {
        index -= 1;
    }

    const range = document.createRange();
    if (typeof range.getBoundingClientRect !== 'function') {
        return null;
    }

    range.setStart(textNode, index);
    range.setEnd(textNode, index + 1);

    const charRect = range.getBoundingClientRect();
    const displayRect = display.getBoundingClientRect();
    if (charRect.height === 0 && charRect.top === 0 && displayRect.height === 0) {
        return null;
    }

    return charRect.top - displayRect.top + display.scrollTop;
}

// Without layout (e.g. jsdom), estimates the line's position from the line count instead.
function estimateLineOffsetTop(display, text, charIndex) {
    const totalLines = text.split('\n').length;
    const currentLine = text.slice(0, charIndex).split('\n').length - 1;
    const computedStyle = window.getComputedStyle(display);
    const paddingTop = parseFloat(computedStyle.paddingTop) || 0;
    const paddingBottom = parseFloat(computedStyle.paddingBottom) || 0;
    const contentHeight = Math.max(0, display.scrollHeight - paddingTop - paddingBottom);
    return paddingTop + currentLine * (contentHeight / totalLines);
}

// Where the player looks while typing: each new snippet starts at the top with the input focused,
// and the code then scrolls along so the next character to type stays in view.
export default function useCodeScroll({ snippetKey, text, correctCharacters, isCompleted }) {
    const codeDisplayRef = useRef(null);
    const typingInputRef = useRef(null);

    useEffect(() => {
        if (snippetKey !== null && !isCompleted) {
            document.documentElement.scrollTop = 0;
            document.body.scrollTop = 0;
            if (codeDisplayRef.current) {
                codeDisplayRef.current.scrollTop = 0;
            }
            typingInputRef.current?.focus({ preventScroll: true });
        }
    }, [snippetKey, isCompleted]);

    useEffect(() => {
        const display = codeDisplayRef.current;
        if (!display || !text || isCompleted) {
            return;
        }

        const maxScrollTop = display.scrollHeight - display.clientHeight;
        if (maxScrollTop <= 0) {
            return;
        }

        const currentLineTop =
            measureCharacterOffsetTop(display, correctCharacters) ??
            estimateLineOffsetTop(display, text, correctCharacters);
        const targetScrollTop = Math.max(0, currentLineTop - display.clientHeight * 0.3);

        display.scrollTop = Math.min(targetScrollTop, maxScrollTop);
    }, [correctCharacters, text, isCompleted]);

    return { codeDisplayRef, typingInputRef };
}
