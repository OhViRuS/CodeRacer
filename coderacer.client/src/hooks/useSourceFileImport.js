import { useEffect, useState } from 'react';
import { fetchImportRules, importSourceFile, validateSourceFile } from '../api/importApi';

// Importing a source file: loads the server's rules (supported extensions and size limit),
// checks a chosen file against them before uploading, then uploads it and keeps the result.
function useSourceFileImport() {
    const [rules, setRules] = useState(null);
    const [rulesError, setRulesError] = useState(null);
    const [imported, setImported] = useState(null);
    const [error, setError] = useState(null);
    const [isImporting, setIsImporting] = useState(false);

    useEffect(() => {
        fetchImportRules()
            .then(setRules)
            .catch(loadError => setRulesError(loadError.message));
    }, []);

    function importFile(file) {
        if (!file) {
            return;
        }

        const validationError = validateSourceFile(file, rules);
        if (validationError) {
            setImported(null);
            setError(validationError);
            return;
        }

        setError(null);
        setIsImporting(true);

        importSourceFile(file)
            .then(setImported)
            .catch(importError => {
                setImported(null);
                setError(importError.message);
            })
            .finally(() => setIsImporting(false));
    }

    return { rules, rulesError, imported, error, isImporting, importFile };
}

export default useSourceFileImport;
