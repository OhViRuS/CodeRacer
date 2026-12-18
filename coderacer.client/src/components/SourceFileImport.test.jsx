import { act, fireEvent, render, screen } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import SourceFileImport from './SourceFileImport';
import { fetchImportRules, importSourceFile } from '../api/importApi';

// Only the requests are mocked; the real validateSourceFile and formatMegabytes run.
vi.mock('../api/importApi', async importOriginal => ({
    ...(await importOriginal()),
    fetchImportRules: vi.fn(),
    importSourceFile: vi.fn()
}));

const rules = { supportedExtensions: ['.cs', '.py'], maxFileSizeBytes: 1024 * 1024 };

const importedFile = {
    fileName: 'main.py',
    language: 'Python',
    content: Array.from({ length: 12 }, (_, index) => `line ${index + 1}`).join('\n'),
    snippets: [{ code: 'def add(a, b):\n    return a + b' }, { code: 'print(add(1, 2))' }]
};

async function renderImport() {
    const onStartChallenge = vi.fn();
    render(<SourceFileImport onStartChallenge={onStartChallenge} />);
    await screen.findByText('Supported: .cs, .py (max 1 MB)');
    return { onStartChallenge };
}

async function chooseFile(file) {
    const input = document.querySelector('input[type="file"]');
    await act(async () => {
        fireEvent.change(input, { target: { files: [file] } });
    });
}

describe('SourceFileImport', () => {
    beforeEach(() => {
        fetchImportRules.mockReset();
        importSourceFile.mockReset();
        fetchImportRules.mockResolvedValue(rules);
    });

    it('waits for the server rules before a file can be chosen', async () => {
        let resolveRules;
        fetchImportRules.mockReturnValue(
            new Promise(resolve => {
                resolveRules = resolve;
            })
        );

        render(<SourceFileImport onStartChallenge={vi.fn()} />);

        expect(screen.getByText('Loading import rules...')).toBeInTheDocument();
        expect(screen.getByRole('button', { name: 'Choose file' })).toBeDisabled();

        await act(async () => resolveRules(rules));
        expect(screen.getByRole('button', { name: 'Choose file' })).toBeEnabled();
        expect(document.querySelector('input[type="file"]')).toHaveAttribute('accept', '.cs,.py');
    });

    it('explains when the rules cannot be loaded', async () => {
        fetchImportRules.mockRejectedValue(new Error('Failed to load import rules'));

        render(<SourceFileImport onStartChallenge={vi.fn()} />);

        expect(await screen.findByText('Failed to load import rules')).toBeInTheDocument();
        expect(screen.getByRole('button', { name: 'Choose file' })).toBeDisabled();
    });

    it('rejects an unsupported file without uploading it', async () => {
        await renderImport();

        await chooseFile(new File(['hello'], 'notes.txt'));

        expect(screen.getByRole('alert')).toHaveTextContent(
            'Unsupported file type. Supported: .cs, .py'
        );
        expect(importSourceFile).not.toHaveBeenCalled();
    });

    it('previews the imported file and its first snippet', async () => {
        importSourceFile.mockResolvedValue(importedFile);
        await renderImport();

        await chooseFile(new File(['print(1)'], 'main.py'));

        expect(screen.getByText('main.py')).toBeInTheDocument();
        expect(screen.getByText(/Python, 12 lines/)).toBeInTheDocument();
        expect(screen.getByText('Extracted snippets (2)')).toBeInTheDocument();
        // The preview stops after 10 lines.
        expect(screen.getByText(/line 10/)).toBeInTheDocument();
        expect(screen.queryByText(/line 11/)).not.toBeInTheDocument();
    });

    it('starts a challenge with all extracted snippets', async () => {
        importSourceFile.mockResolvedValue(importedFile);
        const { onStartChallenge } = await renderImport();

        await chooseFile(new File(['print(1)'], 'main.py'));
        fireEvent.click(screen.getByRole('button', { name: 'Start Challenge' }));

        expect(onStartChallenge).toHaveBeenCalledWith('Python', importedFile.snippets);
    });

    it('says when no snippets could be extracted', async () => {
        importSourceFile.mockResolvedValue({ ...importedFile, snippets: [] });
        await renderImport();

        await chooseFile(new File(['x = 1'], 'tiny.py'));

        expect(screen.getByText('No suitable snippets were found.')).toBeInTheDocument();
        expect(screen.queryByRole('button', { name: 'Start Challenge' })).not.toBeInTheDocument();
    });

    it('shows the server error when the upload fails', async () => {
        importSourceFile.mockRejectedValue(new Error('The file is not a text file.'));
        await renderImport();

        await chooseFile(new File(['\u0000\u0001'], 'binary.cs'));

        expect(screen.getByRole('alert')).toHaveTextContent('The file is not a text file.');
    });

    it('shows that the upload is running', async () => {
        let resolveImport;
        importSourceFile.mockReturnValue(
            new Promise(resolve => {
                resolveImport = resolve;
            })
        );
        await renderImport();

        await chooseFile(new File(['print(1)'], 'main.py'));
        expect(screen.getByRole('button', { name: 'Importing...' })).toBeDisabled();

        await act(async () => resolveImport(importedFile));
        expect(screen.getByRole('button', { name: 'Choose file' })).toBeEnabled();
    });
});
