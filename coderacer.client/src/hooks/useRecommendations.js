import { useEffect, useState } from 'react';
import { fetchRecommendations } from '../api/recommendationsApi';

function useRecommendations(token) {
    const [state, setState] = useState(null);
    const [retryCount, setRetryCount] = useState(0);

    useEffect(() => {
        if (!token) {
            return;
        }

        let cancelled = false;

        fetchRecommendations(token)
            .then(data => {
                if (!cancelled) {
                    setState({
                        token,
                        retryCount,
                        recommendations: data,
                        error: null,
                        errorStatus: null
                    });
                }
            })
            .catch(error => {
                if (!cancelled) {
                    setState({
                        token,
                        retryCount,
                        recommendations: [],
                        error: error.message,
                        errorStatus: error.status ?? null
                    });
                }
            });

        return () => {
            cancelled = true;
        };
    }, [token, retryCount]);

    const currentState =
        token &&
            state?.token === token &&
            state.retryCount === retryCount
            ? state
            : null;

    function retry() {
        setRetryCount(count => count + 1);
    }

    return {
        recommendations: currentState?.recommendations ?? [],
        error: currentState?.error ?? null,
        errorStatus: currentState?.errorStatus ?? null,
        loading: Boolean(token) && currentState === null,
        retry
    };
}

export default useRecommendations;
