import { useEffect, useRef, useState } from 'react';
import usePlayerSearch, { MAX_VISIBLE_RESULTS } from '../hooks/usePlayerSearch';
import '../styles/PlayerSearch.css';

// Compact search button in the top bar that opens a popover to find any registered player's profile.
function PlayerSearch({ onSelectPlayer }) {
    const [isOpen, setIsOpen] = useState(false);
    const { query, setQuery, results, hasMore, loading, error, hasSearched } = usePlayerSearch();
    const containerRef = useRef(null);
    const inputRef = useRef(null);

    useEffect(() => {
        if (!isOpen) {
            return undefined;
        }

        inputRef.current?.focus();

        function handleKeyDown(event) {
            if (event.key === 'Escape') {
                setIsOpen(false);
            }
        }

        function handleMouseDown(event) {
            if (containerRef.current && !containerRef.current.contains(event.target)) {
                setIsOpen(false);
            }
        }

        window.addEventListener('keydown', handleKeyDown);
        document.addEventListener('mousedown', handleMouseDown);
        return () => {
            window.removeEventListener('keydown', handleKeyDown);
            document.removeEventListener('mousedown', handleMouseDown);
        };
    }, [isOpen]);

    if (!onSelectPlayer) {
        return null;
    }

    function handleSelect(player) {
        setIsOpen(false);
        setQuery('');
        onSelectPlayer(player.id, player.userName);
    }

    return (
        <div ref={containerRef} className="player-search-section">
            <button
                type="button"
                className="secondary-btn player-search-toggle"
                onClick={() => setIsOpen(open => !open)}
                aria-label="Search players"
                aria-expanded={isOpen}
                title="Search players"
            >
                <svg
                    viewBox="0 0 24 24"
                    fill="none"
                    stroke="currentColor"
                    strokeWidth="2"
                    strokeLinecap="round"
                    strokeLinejoin="round"
                    aria-hidden="true"
                >
                    <circle cx="11" cy="11" r="7" />
                    <line x1="21" y1="21" x2="16.65" y2="16.65" />
                </svg>
            </button>

            {isOpen && (
                <div className="player-search-popover">
                    <input
                        ref={inputRef}
                        type="search"
                        className="player-search-input"
                        value={query}
                        onChange={event => setQuery(event.target.value)}
                        placeholder="Search player by username..."
                        aria-label="Search player by username"
                        autoComplete="off"
                        spellCheck={false}
                    />

                    {loading && <p className="player-search-status">Searching players...</p>}

                    {error && (
                        <p className="auth-error" role="alert">
                            {error}
                        </p>
                    )}

                    {hasSearched && !error && results.length === 0 && (
                        <p className="player-search-status">No players found.</p>
                    )}

                    {hasSearched && !error && results.length > 0 && (
                        <>
                            <div
                                className="player-search-results"
                                role="group"
                                aria-label="Matching players"
                            >
                                {results.map(player => (
                                    <button
                                        key={player.id}
                                        type="button"
                                        className="player-search-result-btn"
                                        onClick={() => handleSelect(player)}
                                    >
                                        {player.userName}
                                    </button>
                                ))}
                                {hasMore && (
                                    <span className="player-search-more" aria-hidden="true">
                                        ...
                                    </span>
                                )}
                            </div>
                            {hasMore && (
                                <p className="player-search-status">
                                    Showing top {MAX_VISIBLE_RESULTS} matches — keep typing to
                                    narrow down.
                                </p>
                            )}
                        </>
                    )}
                </div>
            )}
        </div>
    );
}

export default PlayerSearch;
