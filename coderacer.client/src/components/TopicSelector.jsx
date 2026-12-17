import FilterSelector from './FilterSelector';
import useFilterOptions from '../hooks/useFilterOptions';
import { fetchTopics } from '../api/codeSnippetsApi';

function TopicSelector({ selectedLanguage, selectedTopic, onTopicSelected }) {
    const { options, error } = useFilterOptions(
        () => fetchTopics(selectedLanguage),
        [selectedLanguage]
    );

    return (
        <FilterSelector
            title="Topic"
            error={error}
            options={[
                { value: null, label: 'Any' },
                ...options.map(topic => ({ value: topic, label: topic }))
            ]}
            selected={selectedTopic ?? null}
            onSelect={onTopicSelected}
        />
    );
}

export default TopicSelector;
