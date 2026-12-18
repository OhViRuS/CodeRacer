import FilterSelector from './FilterSelector';
import useFilterOptions from '../hooks/useFilterOptions';
import { fetchDifficulties } from '../api/codeSnippetsApi';

function DifficultySelector({ selectedDifficulty, onDifficultySelected }) {
    const { options, error } = useFilterOptions(fetchDifficulties, []);

    return (
        <FilterSelector
            title="Difficulty"
            error={error}
            options={[
                { value: null, label: 'Any' },
                ...options.map(difficulty => ({ value: difficulty, label: difficulty }))
            ]}
            selected={selectedDifficulty ?? null}
            onSelect={onDifficultySelected}
        />
    );
}

export default DifficultySelector;
