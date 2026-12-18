import FilterButtonGroup from './FilterButtonGroup';
import { LANGUAGE_LABELS } from '../utils/languageLabels';

const SORT_OPTIONS = [
    { value: 'TypingSpeed', label: 'Typing Speed' },
    { value: 'Accuracy', label: 'Accuracy' }
];

function leaderboardButtonClass(isSelected) {
    return `leaderboard-btn ${isSelected ? 'selected' : ''}`;
}

function FilterRow({ label, children }) {
    return (
        <div className="leaderboard-filter-group">
            <span className="leaderboard-filter-label">{label}</span>
            {children}
        </div>
    );
}

// The leaderboard's filter buttons. Only shows choices; the selected values and what happens
// on a change come from useLeaderboard.
function LeaderboardFilters({ filters, options, onSortBy, onLanguage, onDifficulty, onTopic }) {
    const groupProps = {
        className: 'leaderboard-filter-buttons',
        buttonClassName: leaderboardButtonClass
    };

    return (
        <div className="leaderboard-filters">
            <FilterRow label="Sort By:">
                <FilterButtonGroup
                    {...groupProps}
                    options={SORT_OPTIONS}
                    selected={filters.sortBy}
                    onSelect={onSortBy}
                />
            </FilterRow>

            <FilterRow label="Language:">
                <FilterButtonGroup
                    {...groupProps}
                    options={options.languages.map(language => ({
                        value: language,
                        label: LANGUAGE_LABELS[language] ?? language
                    }))}
                    selected={filters.language}
                    onSelect={onLanguage}
                />
            </FilterRow>

            <FilterRow label="Difficulty:">
                <FilterButtonGroup
                    {...groupProps}
                    options={options.difficulties.map(difficulty => ({
                        value: difficulty,
                        label: difficulty
                    }))}
                    selected={filters.difficulty}
                    onSelect={onDifficulty}
                />
            </FilterRow>

            {options.topics.length > 0 && (
                <FilterRow label="Topic:">
                    <FilterButtonGroup
                        {...groupProps}
                        options={[
                            { value: null, label: 'All Topics' },
                            ...options.topics.map(topic => ({ value: topic, label: topic }))
                        ]}
                        selected={filters.topic}
                        onSelect={onTopic}
                    />
                </FilterRow>
            )}
        </div>
    );
}

export default LeaderboardFilters;
