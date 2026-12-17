import { useEffect, useState } from 'react';
import { fetchLeaderboard } from '../api/leaderboardApi';
import { fetchDifficulties, fetchLanguages, fetchTopics } from '../api/codeSnippetsApi';

// Shown until the server's lists arrive, and kept if loading them fails.
export const DEFAULT_LANGUAGES = ['Python', 'JavaScript', 'CSharp', 'Cpp'];
export const DEFAULT_DIFFICULTIES = ['Easy', 'Medium', 'Hard'];

// The leaderboard's filters, the options for them and the loaded entries.
// Choosing the already selected value does nothing; changing the language resets the topic,
// because topics belong to a language.
function useLeaderboard() {
    const [sortBy, setSortBy] = useState('TypingSpeed');
    const [language, setLanguage] = useState('Python');
    const [difficulty, setDifficulty] = useState('Easy');
    const [topic, setTopic] = useState(null);

    const [languages, setLanguages] = useState(DEFAULT_LANGUAGES);
    const [difficulties, setDifficulties] = useState(DEFAULT_DIFFICULTIES);
    const [topics, setTopics] = useState([]);

    const [entries, setEntries] = useState(null);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState(null);
    const [refreshKey, setRefreshKey] = useState(0);

    // Available languages and difficulties, loaded once.
    useEffect(() => {
        let cancelled = false;

        Promise.all([fetchLanguages(), fetchDifficulties()])
            .then(([loadedLanguages, loadedDifficulties]) => {
                if (!cancelled) {
                    setLanguages(loadedLanguages);
                    setDifficulties(loadedDifficulties);
                }
            })
            .catch(() => {
                // Keep the default options.
            });

        return () => {
            cancelled = true;
        };
    }, []);

    // Topics of the selected language.
    useEffect(() => {
        let cancelled = false;

        fetchTopics(language)
            .then(loadedTopics => {
                if (!cancelled) {
                    setTopics(loadedTopics);
                }
            })
            .catch(() => {
                if (!cancelled) {
                    setTopics([]);
                }
            });

        return () => {
            cancelled = true;
        };
    }, [language]);

    // The entries, whenever a filter changes or the player refreshes.
    useEffect(() => {
        let cancelled = false;
        queueMicrotask(() => {
            if (!cancelled) {
                setLoading(true);
                setError(null);
            }
        });

        fetchLeaderboard({ sortBy, language, difficulty, topic })
            .then(data => {
                if (!cancelled) {
                    setEntries(data);
                    setError(null);
                }
            })
            .catch(loadError => {
                if (!cancelled) {
                    setError(loadError.message);
                }
            })
            .finally(() => {
                if (!cancelled) {
                    setLoading(false);
                }
            });

        return () => {
            cancelled = true;
        };
    }, [sortBy, language, difficulty, topic, refreshKey]);

    function startLoading() {
        setLoading(true);
        setError(null);
    }

    // Returns a setter that ignores the value that is already selected.
    function selectFilter(current, setValue, onChange) {
        return value => {
            if (value === current) {
                return;
            }

            setValue(value);
            onChange?.();
            startLoading();
        };
    }

    return {
        filters: { sortBy, language, difficulty, topic },
        options: { languages, difficulties, topics },
        entries,
        loading,
        error,
        selectSortBy: selectFilter(sortBy, setSortBy),
        selectLanguage: selectFilter(language, setLanguage, () => {
            setTopic(null);
            setTopics([]); // stale topics would otherwise show until the new ones load
        }),
        selectDifficulty: selectFilter(difficulty, setDifficulty),
        selectTopic: selectFilter(topic, setTopic),
        refresh() {
            startLoading();
            setRefreshKey(key => key + 1);
        }
    };
}

export default useLeaderboard;
