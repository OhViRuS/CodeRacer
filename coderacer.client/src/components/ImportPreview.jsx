import { LANGUAGE_LABELS } from '../utils/languageLabels';

export const PREVIEW_LINES = 10;

// What was imported: the file, its first lines and the first extracted snippet,
// with a button to start a challenge on all extracted snippets.
function ImportPreview({ imported, onStartChallenge }) {
    const lines = imported.content.split('\n');
    const snippets = imported.snippets ?? [];
    const firstSnippet = snippets[0] ?? null;

    return (
        <>
            <p>
                <strong>{imported.fileName}</strong>
                {' - '}
                {LANGUAGE_LABELS[imported.language] ?? imported.language}
                {', '}
                {lines.length} lines
            </p>

            <pre>
                {lines.slice(0, PREVIEW_LINES).join('\n')}
                {lines.length > PREVIEW_LINES ? '\n...' : ''}
            </pre>

            <h4>Extracted snippets ({snippets.length})</h4>

            {firstSnippet ? (
                <>
                    <p>
                        <strong>First snippet of {snippets.length}</strong>
                    </p>

                    <pre>{firstSnippet.code}</pre>

                    <button
                        className="primary-btn"
                        onClick={() => onStartChallenge(imported.language, snippets)}
                    >
                        Start Challenge
                    </button>
                </>
            ) : (
                <p>No suitable snippets were found.</p>
            )}
        </>
    );
}

export default ImportPreview;
