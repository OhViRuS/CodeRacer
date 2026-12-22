import { describe, expect, it } from 'vitest';
import { findTextPosition } from './useCodeScroll';

function createDisplay(html) {
    const pre = document.createElement('pre');
    pre.innerHTML = html;
    return pre;
}

describe('findTextPosition', () => {
    it('finds the text node and offset across multiple inline spans', () => {
        const display = createDisplay(
            '<span class="code-char-correct">ab</span>' +
                '<span class="code-char-current">c</span>' +
                '<span class="code-char-remaining">de</span>'
        );

        const atStart = findTextPosition(display, 0);
        expect(atStart.node.data).toBe('ab');
        expect(atStart.offset).toBe(0);

        const atCurrent = findTextPosition(display, 2);
        expect(atCurrent.node.data).toBe('c');
        expect(atCurrent.offset).toBe(0);

        const atEnd = findTextPosition(display, 4);
        expect(atEnd.node.data).toBe('de');
        expect(atEnd.offset).toBe(1);
    });

    it('skips empty spans and empty text nodes', () => {
        const display = createDisplay('<span></span><span>ab</span><span></span><span>cd</span>');
        display.insertBefore(document.createTextNode(''), display.firstChild);
        display.querySelectorAll('span')[2].appendChild(document.createTextNode(''));

        const position = findTextPosition(display, 2);
        expect(position.node.data).toBe('cd');
        expect(position.offset).toBe(0);
    });

    it('clamps an index past the end to the last character of the last non-empty text node', () => {
        const display = createDisplay('<span>ab</span><span>cd</span><span></span>');

        const position = findTextPosition(display, 99);
        expect(position.node.data).toBe('cd');
        expect(position.offset).toBe(1);
    });

    it('returns null when the display contains no text', () => {
        const display = createDisplay('<span></span><span class="code-caret-end"></span>');

        expect(findTextPosition(display, 0)).toBeNull();
    });
});
