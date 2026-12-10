import { useEffect } from 'react';
import useRecommendations from '../hooks/useRecommendations';
import { LANGUAGE_LABELS } from '../utils/languageLabels';
import '../styles/Recommendations.css';

const CATEGORY_LABELS = {
    Starter: 'Starter',
    AccuracyPractice: 'Accuracy Practice',
    SpeedPractice: 'Speed Practice',
    LevelUp: 'Level Up',
    ExploreNew: 'Explore New'
};

function Recommendations({
    token,
    onStartChallenge,
    onSessionExpired
}) {
    const {
        recommendations,
        loading,
        error,
        errorStatus,
        retry
    } = useRecommendations(token);

    useEffect(() => {
        if (errorStatus === 401) {
            onSessionExpired();
        }
    }, [errorStatus, onSessionExpired]);

    if (!token || errorStatus === 401) {
        return null;
    }

    return (
        <section className="recommendations-section">
            <h2>Recommended Challenges</h2>

            {loading ? (
                <p>Loading recommendations...</p>
            ) : error ? (
                <>
                    <p className="auth-error">{error}</p>

                    <button
                        type="button"
                        className="secondary-btn"
                        onClick={retry}
                    >
                        Retry
                    </button>
                </>
            ) : recommendations.length === 0 ? (
                <p>No recommendations available.</p>
            ) : (
                <div className="recommendations-list">
                    {recommendations.map(recommendation => (
                        <div
                            key={recommendation.snippetId}
                            className="recommendation-card"
                        >
                            <h3>
                                {CATEGORY_LABELS[recommendation.category]
                                    ?? recommendation.category}
                            </h3>

                            <p className="recommendation-meta">
                                {LANGUAGE_LABELS[recommendation.language] ?? recommendation.language}
                                {' · '}
                                {recommendation.difficulty}
                                {' · '}
                                {recommendation.topic}
                            </p>

                            <p className="recommendation-reason">
                                {recommendation.reason}
                            </p>

                            <button
                                type="button"
                                className="primary-btn"
                                onClick={() =>
                                    onStartChallenge(recommendation.snippetId)
                                }
                            >
                                Start Challenge
                            </button>
                        </div>
                    ))}
                </div>
            )}
        </section>
    );
}

export default Recommendations;
