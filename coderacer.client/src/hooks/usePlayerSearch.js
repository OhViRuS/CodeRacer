import { useEffect, useState } from 'react';
import { searchPublicProfiles } from '../api/profileApi';

const SEARCH_DEBOUNCE_MS = 250;
export const MAX_VISIBLE_RESULTS = 5;

// Debounced username lookup for finding other players' public profiles.
// Requests one extra item so the UI can show "..." when more matches exist beyond the cap.
function usePlayerSearch() {
    const [query, setQuery] = useState('');
    const [state, setState] = useState({
        settledQuery: '',
        results: [],
        error: null
    });

    const trimmedQuery = query.trim();

    useEffect(() => {
        if (!trimmedQuery) {
            return undefined;
        }

        let cancelled = false;
        const timer = setTimeout(() => {
            searchPublicProfiles(trimmedQuery, MAX_VISIBLE_RESULTS + 1)
                .then(matches => {
                    if (!cancelled) {
                        setState({ settledQuery: trimmedQuery, results: matches, error: null });
                    }
                })
                .catch(searchError => {
                    if (!cancelled) {
                        setState({
                            settledQuery: trimmedQuery,
                            results: [],
                            error: searchError.message
                        });
                    }
                });
        }, SEARCH_DEBOUNCE_MS);

        return () => {
            cancelled = true;
            clearTimeout(timer);
        };
    }, [trimmedQuery]);

    const isSettled = Boolean(trimmedQuery) && state.settledQuery === trimmedQuery;
    const settledResults = isSettled ? state.results : [];

    return {
        query,
        setQuery,
        results: settledResults.slice(0, MAX_VISIBLE_RESULTS),
        hasMore: settledResults.length > MAX_VISIBLE_RESULTS,
        loading: Boolean(trimmedQuery) && !isSettled,
        error: isSettled ? state.error : null,
        hasSearched: isSettled
    };
}

export default usePlayerSearch;
