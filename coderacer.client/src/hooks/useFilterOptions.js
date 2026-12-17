import { useEffect, useState } from 'react';

// Loads the choices for one filter (languages, difficulties, topics) with loadOptions().
// It loads again whenever a value in `dependencies` changes (e.g. topics per language) and
// ignores answers that arrive after a newer request. On failure the error message is returned
// and the options stay as they were.
function useFilterOptions(loadOptions, dependencies) {
    const [options, setOptions] = useState([]);
    const [error, setError] = useState(null);

    useEffect(() => {
        let cancelled = false;

        loadOptions()
            .then(data => {
                if (!cancelled) {
                    setOptions(data);
                    setError(null);
                }
            })
            .catch(loadError => {
                if (!cancelled) {
                    setError(loadError.message);
                }
            });

        return () => {
            cancelled = true;
        };
        // loadOptions is recreated every render; the caller lists what it really depends on.
        // eslint-disable-next-line react-hooks/exhaustive-deps
    }, dependencies);

    return { options, error };
}

export default useFilterOptions;
