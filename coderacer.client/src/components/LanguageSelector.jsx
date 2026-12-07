import { useEffect, useState } from 'react';
import { fetchLanguages } from '../api/codeSnippetsApi';
import { LANGUAGE_LABELS } from '../utils/languageLabels';

function LanguageSelector({ selectedLanguage, onLanguageSelected }) {
    const [languages, setLanguages] = useState([]);
    const [error, setError] = useState(null);

    // Load the list of available languages once.
    useEffect(() => {
        fetchLanguages()
            .then(setLanguages)
            .catch(e => setError(e.message));
    }, []);

    return (
        <div className="filter-group">
            <h3>Language</h3>

            {error && <p className="filter-error">{error}</p>}

            <div className="button-container wrap-buttons">
                {languages.map(name => (
                    <button
                        key={name}
                        className={
                            selectedLanguage === name
                                ? 'primary-btn selected'
                                : 'secondary-btn'
                        }
                        aria-pressed={selectedLanguage === name}
                        onClick={() => onLanguageSelected(name)}
                    >
                        {LANGUAGE_LABELS[name] ?? name}
                    </button>
                ))}
            </div>
        </div>
    );
}

export default LanguageSelector;
