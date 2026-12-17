import { useRef } from 'react';
import { formatMegabytes } from '../api/importApi';
import ImportPreview from './ImportPreview';
import useSourceFileImport from '../hooks/useSourceFileImport';
import '../styles/SourceFileImport.css';

// The "Import your own code" card. The rules, checking and uploading live in
// useSourceFileImport and the result is shown by ImportPreview; this component only offers
// the file picker and shows the import's status.
function SourceFileImport({ onStartChallenge }) {
    const inputRef = useRef(null);
    const { rules, rulesError, imported, error, isImporting, importFile } = useSourceFileImport();

    function handleFileChange(event) {
        const input = event.target;
        const file = input.files[0];

        // Reset so the same file can be selected again.
        input.value = '';

        importFile(file);
    }

    return (
        <div className="lobby-card import-card">
            <h3>Import your own code</h3>

            <p>
                {rules
                    ? `Supported: ${rules.supportedExtensions.join(', ')} (max ${formatMegabytes(rules.maxFileSizeBytes)})`
                    : (rulesError ?? 'Loading import rules...')}
            </p>

            <input
                ref={inputRef}
                type="file"
                accept={rules?.supportedExtensions.join(',')}
                onChange={handleFileChange}
                hidden
            />

            <button
                className="secondary-btn"
                onClick={() => inputRef.current.click()}
                disabled={isImporting || !rules}
            >
                {isImporting ? 'Importing...' : 'Choose file'}
            </button>

            {error && (
                <p className="import-error" role="alert">
                    {error}
                </p>
            )}

            {imported && <ImportPreview imported={imported} onStartChallenge={onStartChallenge} />}
        </div>
    );
}

export default SourceFileImport;
