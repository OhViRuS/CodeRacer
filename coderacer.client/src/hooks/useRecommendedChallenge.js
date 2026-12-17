import { useState } from 'react';
import useSnippetById from './useSnippetById';

// A challenge started from a recommendation: remembers which snippet was chosen and loads it.
// `isActive` is true from start(snippetId) until exit().
function useRecommendedChallenge() {
    const [snippetId, setSnippetId] = useState(null);
    const { snippet, error, isLoading } = useSnippetById(snippetId);

    return {
        isActive: Boolean(snippetId),
        snippetId,
        snippet,
        error,
        isLoading,
        start: setSnippetId,
        exit() {
            setSnippetId(null);
        }
    };
}

export default useRecommendedChallenge;
