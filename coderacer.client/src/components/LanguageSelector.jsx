import FilterSelector from './FilterSelector';
import useFilterOptions from '../hooks/useFilterOptions';
import { fetchLanguages } from '../api/codeSnippetsApi';
import { LANGUAGE_LABELS } from '../utils/languageLabels';

function LanguageSelector({ selectedLanguage, onLanguageSelected }) {
    const { options, error } = useFilterOptions(fetchLanguages, []);

    return (
        <FilterSelector
            title="Language"
            error={error}
            options={options.map(name => ({ value: name, label: LANGUAGE_LABELS[name] ?? name }))}
            selected={selectedLanguage}
            onSelect={onLanguageSelected}
        />
    );
}

export default LanguageSelector;
