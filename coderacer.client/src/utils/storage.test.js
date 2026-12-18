import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { readStorage, removeStorage, STORAGE_KEYS, writeStorage } from './storage';

describe('storage', () => {
    beforeEach(() => {
        localStorage.clear();
        vi.spyOn(console, 'error').mockImplementation(() => {});
    });

    afterEach(() => {
        vi.restoreAllMocks();
    });

    it('writes, reads and removes a value', () => {
        writeStorage(STORAGE_KEYS.LANGUAGE, 'Python');
        expect(readStorage(STORAGE_KEYS.LANGUAGE)).toBe('Python');

        removeStorage(STORAGE_KEYS.LANGUAGE);
        expect(readStorage(STORAGE_KEYS.LANGUAGE)).toBeNull();
    });

    it('returns null instead of throwing when storage cannot be read', () => {
        vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
            throw new Error('SecurityError');
        });

        expect(readStorage(STORAGE_KEYS.AUTH_TOKEN)).toBeNull();
        expect(console.error).toHaveBeenCalled();
    });

    it('does not throw when storage is full or blocked', () => {
        vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
            throw new Error('QuotaExceededError');
        });
        vi.spyOn(Storage.prototype, 'removeItem').mockImplementation(() => {
            throw new Error('SecurityError');
        });

        expect(() => writeStorage(STORAGE_KEYS.LOBBY, 'ABC123')).not.toThrow();
        expect(() => removeStorage(STORAGE_KEYS.LOBBY)).not.toThrow();
        expect(console.error).toHaveBeenCalledTimes(2);
    });
});
