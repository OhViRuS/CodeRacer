import TypingChallenge from './TypingChallenge';

// A recommended challenge: shows loading or the loading error (with a way back) until the
// snippet is there, then the challenge itself.
function RecommendedChallenge({ challenge, token, onSessionExpired, onResultSaved }) {
    if (challenge.isLoading || challenge.error) {
        return (
            <div className="typing-challenge">
                {challenge.error ? (
                    <p className="auth-error">{challenge.error}</p>
                ) : (
                    <p className="challenge-placeholder">Loading challenge...</p>
                )}

                <div className="back-to-lobby">
                    <button type="button" className="secondary-btn" onClick={challenge.exit}>
                        Back to Lobby
                    </button>
                </div>
            </div>
        );
    }

    return (
        <TypingChallenge
            key={challenge.snippetId}
            codeSnippet={challenge.snippet}
            token={token}
            onSessionExpired={onSessionExpired}
            onResultSaved={onResultSaved}
            onExit={challenge.exit}
        />
    );
}

export default RecommendedChallenge;
