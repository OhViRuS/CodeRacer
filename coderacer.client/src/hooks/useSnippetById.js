import { useEffect, useState } from 'react';
import { fetchCodeSnippetById } from '../api/codeSnippetsApi';

function useSnippetById(snippetId) {
    const [state, setState] = useState({
        snippetId,
        snippet: null,
        error: null
    });

    if (state.snippetId !== snippetId) {
        setState({
            snippetId,
            snippet: null,
            error: null
        });
    }

    useEffect(() => {
        if (!snippetId) {
            return;
        }

        let cancelled = false;

        fetchCodeSnippetById(snippetId)
            .then(snippet => {
                if (!cancelled) {
                    setState({
                        snippetId,
                        snippet,
                        error: null
                    });
                }
            })
            .catch(error => {
                if (!cancelled) {
                    setState({
                        snippetId,
                        snippet: null,
                        error: error.message
                    });
                }
            });

        return () => {
            cancelled = true;
        };
    }, [snippetId]);

    const snippet = state.snippetId === snippetId
        ? state.snippet
        : null;

    const error = state.snippetId === snippetId
        ? state.error
        : null;

    return {
        snippet,
        error,
        isLoading: Boolean(snippetId) && !snippet && !error
    };
}

export default useSnippetById;
