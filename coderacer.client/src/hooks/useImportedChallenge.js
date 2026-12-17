import { useState } from 'react';

// A challenge made from an imported source file: its language, its snippets and which one
// the player is on. `isActive` is true from start() until exit().
function useImportedChallenge() {
    const [language, setLanguage] = useState(null);
    const [snippets, setSnippets] = useState([]);
    const [index, setIndex] = useState(0);

    return {
        isActive: Boolean(language),
        language,
        currentSnippet: snippets[index] ?? null,
        hasNextSnippet: snippets.length > 0 && index < snippets.length - 1,
        start(nextLanguage, nextSnippets) {
            setSnippets(nextSnippets);
            setIndex(0);
            setLanguage(nextLanguage);
        },
        next() {
            setIndex(current => current + 1);
        },
        exit() {
            setLanguage(null);
            setSnippets([]);
            setIndex(0);
        }
    };
}

export default useImportedChallenge;
