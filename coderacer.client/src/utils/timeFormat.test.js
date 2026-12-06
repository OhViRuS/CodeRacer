import { describe, expect, it } from 'vitest';
import {
    formatDateTime,
    formatDuration,
    parseTimeSpan,
    toTimeSpanString
} from './timeFormat';

describe('toTimeSpanString', () => {
    it('formats seconds as a server TimeSpan', () => {
        expect(toTimeSpanString(65.5)).toBe('00:01:05.5000000');
    });

    it('raises zero to the 1 millisecond minimum the server accepts', () => {
        expect(toTimeSpanString(0)).toBe('00:00:00.0010000');
    });

    it('caps values at just under one day', () => {
        expect(toTimeSpanString(100000)).toBe('23:59:59.0000000');
    });
});

describe('parseTimeSpan', () => {
    it('reads hours, minutes, seconds and the fraction', () => {
        expect(parseTimeSpan('00:01:05.5000000')).toBe(65.5);
    });

    it('reads a leading day count', () => {
        expect(parseTimeSpan('1.02:00:00')).toBe(93600);
    });

    it('returns null for missing or malformed values', () => {
        expect(parseTimeSpan(null)).toBeNull();
        expect(parseTimeSpan('')).toBeNull();
        expect(parseTimeSpan('not a time')).toBeNull();
    });

    it('reads back what toTimeSpanString writes', () => {
        expect(parseTimeSpan(toTimeSpanString(12.3))).toBeCloseTo(12.3);
    });
});

describe('formatDuration', () => {
    it('shows seconds under a minute', () => {
        expect(formatDuration(12.3)).toBe('12.3 s');
    });

    it('shows minutes once a minute has passed', () => {
        expect(formatDuration(75.5)).toBe('1:15.5');
        expect(formatDuration(65)).toBe('1:05.0');
    });

    it('rolls over to minutes when rounding reaches 60 seconds', () => {
        expect(formatDuration(59.96)).toBe('1:00.0');
    });

    it('shows a dash when there is no value', () => {
        expect(formatDuration(null)).toBe('—');
        expect(formatDuration(undefined)).toBe('—');
    });
});

describe('formatDateTime', () => {
    it('shows a dash when there is no value', () => {
        expect(formatDateTime(null)).toBe('—');
    });
});
