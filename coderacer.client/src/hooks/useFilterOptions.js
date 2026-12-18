import { useEffect, useState } from 'react';

// Loads the choices for one filter (languages, difficulties, topics) with loadOptions().
// It loads again whenever a value in `dependencies` changes (e.g. topics per language) and
// ignores answers that arrive after a newer request. Each result is stored with the
// dependencies it was loaded for, and only a result for the current ones is returned: while a
// new load runs, or after it fails, there are no options, so choices that belong to an earlier
// dependency (another language's topics) can never be picked. On failure the error is returned.
function useFilterOptions(loadOptions, dependencies) {
    const key = JSON.stringify(dependencies);
    const [result, setResult] = useState({ key: null, options: [], error: null });

    useEffect(() => {
        let cancelled = false;

        loadOptions()
            .then(data => {
                if (!cancelled) {
                    setResult({ key, options: data, error: null });
                }
            })
            .catch(loadError => {
                if (!cancelled) {
                    setResult({ key, options: [], error: loadError.message });
                }
            });

        return () => {
            cancelled = true;
        };
        // loadOptions is recreated every render; the caller lists what it really depends on.
        // eslint-disable-next-line react-hooks/exhaustive-deps
    }, [key]);

    const isCurrent = result.key === key;

    return {
        options: isCurrent ? result.options : [],
        error: isCurrent ? result.error : null
    };
}

export default useFilterOptions;
