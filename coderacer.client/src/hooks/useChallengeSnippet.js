import { useEffect, useMemo, useState } from 'react';
import { fetchCodeSnippet } from '../api/codeSnippetsApi';

// Decides which snippet a challenge uses. A snippet given by the caller wins, in this order:
// the multiplayer race's snippet, an imported snippet, a ready snippet (e.g. a recommendation).
// Only when none is given is a snippet loaded for the language / difficulty / topic filters.
function useChallengeSnippet({
    language,
    difficulty = null,
    topic = null,
    codeSnippet = null,
    importedSnippet = null,
    multiplayerSnippet = null
}) {
    const [fetchedSnippet, setFetchedSnippet] = useState(null);
    const [error, setError] = useState(null);

    const hasGivenSnippet = Boolean(importedSnippet || multiplayerSnippet || codeSnippet);

    useEffect(() => {
        if (hasGivenSnippet) {
            return;
        }

        let cancelled = false;

        fetchCodeSnippet(language, difficulty, topic)
            .then(data => {
                if (!cancelled) {
                    setFetchedSnippet(data);
                    setError(null);
                }
            })
            .catch(fetchError => {
                if (!cancelled) {
                    setError(fetchError.message);
                }
            });

        return () => {
            cancelled = true;
        };
    }, [language, difficulty, topic, hasGivenSnippet]);

    const importedCode = importedSnippet?.code ?? null;
    const normalizedImportedSnippet = useMemo(
        () => (importedCode !== null ? { codeText: importedCode } : null),
        [importedCode]
    );

    const snippet = multiplayerSnippet
        ? multiplayerSnippet
        : (normalizedImportedSnippet ?? codeSnippet ?? fetchedSnippet);

    return { snippet, error };
}

export default useChallengeSnippet;
