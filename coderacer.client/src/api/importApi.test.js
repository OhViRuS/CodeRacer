import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
    fetchImportRules,
    formatMegabytes,
    importSourceFile,
    validateSourceFile
} from './importApi';
import { jsonResponse, textResponse } from '../test/http';

const rules = {
    supportedExtensions: ['.cs', '.py'],
    maxFileSizeBytes: 1024 * 1024
};

function fakeFile(name, size) {
    return { name, size };
}

describe('validateSourceFile', () => {
    it('accepts a supported file within the size limit', () => {
        expect(validateSourceFile(fakeFile('Program.cs', 200), rules)).toBeNull();
    });

    it('checks the extension case-insensitively', () => {
        expect(validateSourceFile(fakeFile('MAIN.PY', 200), rules)).toBeNull();
    });

    it('rejects an unsupported extension and lists the supported ones', () => {
        expect(validateSourceFile(fakeFile('notes.txt', 200), rules)).toBe(
            'Unsupported file type. Supported: .cs, .py'
        );
    });

    it('rejects an empty file', () => {
        expect(validateSourceFile(fakeFile('empty.cs', 0), rules)).toBe('The file is empty.');
    });

    it('rejects a file over the limit', () => {
        expect(validateSourceFile(fakeFile('big.cs', 1024 * 1024 + 1), rules)).toBe(
            'The file is larger than 1 MB.'
        );
    });

    it('accepts a file exactly at the limit', () => {
        expect(validateSourceFile(fakeFile('edge.cs', 1024 * 1024), rules)).toBeNull();
    });
});

describe('formatMegabytes', () => {
    it('converts bytes to megabytes', () => {
        expect(formatMegabytes(2 * 1024 * 1024)).toBe('2 MB');
        expect(formatMegabytes(512 * 1024)).toBe('0.5 MB');
    });
});

describe('import requests', () => {
    const fetchMock = vi.fn();

    beforeEach(() => {
        fetchMock.mockReset();
        vi.stubGlobal('fetch', fetchMock);
    });

    afterEach(() => {
        vi.unstubAllGlobals();
    });

    it('loads the import rules', async () => {
        fetchMock.mockResolvedValue(jsonResponse(rules));

        await expect(fetchImportRules()).resolves.toEqual(rules);
        expect(fetchMock).toHaveBeenCalledWith('/api/import/rules');
    });

    it('throws when the rules cannot be loaded', async () => {
        fetchMock.mockResolvedValue(jsonResponse({}, { status: 500 }));

        await expect(fetchImportRules()).rejects.toThrow('Failed to load import rules');
    });

    it('uploads the file as multipart form data', async () => {
        const imported = { fileName: 'a.py', snippets: [] };
        fetchMock.mockResolvedValue(jsonResponse(imported));
        const file = new File(['print(1)'], 'a.py');

        await expect(importSourceFile(file)).resolves.toEqual(imported);

        const [url, options] = fetchMock.mock.calls[0];
        expect(url).toBe('/api/import');
        expect(options.method).toBe('POST');
        expect(options.body).toBeInstanceOf(FormData);
        expect(options.body.get('file').name).toBe('a.py');
    });

    it('reports a 413 as too large even without a body', async () => {
        fetchMock.mockResolvedValue(textResponse({ status: 413 }));

        await expect(importSourceFile(new File(['x'], 'a.py'))).rejects.toThrow(
            'The file is too large.'
        );
    });

    it('uses the server message for other errors', async () => {
        fetchMock.mockResolvedValue(
            jsonResponse({ message: 'The file is not a text file.' }, { status: 400 })
        );

        await expect(importSourceFile(new File(['x'], 'a.py'))).rejects.toThrow(
            'The file is not a text file.'
        );
    });

    it('falls back to a generic message when the error body is not JSON', async () => {
        fetchMock.mockResolvedValue(textResponse({ status: 415 }));

        await expect(importSourceFile(new File(['x'], 'a.py'))).rejects.toThrow(
            'Failed to import file'
        );
    });
});
