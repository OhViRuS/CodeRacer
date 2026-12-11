import { NETWORK_ERROR_MESSAGE } from './apiErrors';

export function fetchLanguages() {
    return fetch('/api/codesnippets/languages')
        .then(response => {
            if (!response.ok) {
                throw new Error('Failed to load languages');
            }

            return response.json();
        })
        .then(data => {
            if (!Array.isArray(data)) {
                throw new Error('Invalid languages response');
            }

            return data;
        });
}

export function fetchDifficulties() {
    return fetch('/api/codesnippets/difficulties')
        .then(response => {
            if (!response.ok) {
                throw new Error('Failed to load difficulties');
            }

            return response.json();
        })
        .then(data => {
            if (!Array.isArray(data)) {
                throw new Error('Invalid difficulties response');
            }

            return data;
        });
}

export function fetchTopics(language = null) {
    const url = language
        ? `/api/codesnippets/topics?language=${encodeURIComponent(language)}`
        : '/api/codesnippets/topics';

    return fetch(url)
        .then(response => {
            if (!response.ok) {
                throw new Error('Failed to load topics');
            }

            return response.json();
        })
        .then(data => {
            if (!Array.isArray(data)) {
                throw new Error('Invalid topics response');
            }

            return data;
        });
}

export function fetchCodeSnippet(language, difficulty = null, topic = null) {
    const params = new URLSearchParams();
    if (language) {
        params.append('language', language);
    }
    if (difficulty) {
        params.append('difficulty', difficulty);
    }
    if (topic) {
        params.append('topic', topic);
    }

    const query = params.toString();
    const url = query ? `/api/codesnippets/random?${query}` : '/api/codesnippets/random';

    return fetch(url)
        .then(response => {
            if (response.status === 404) {
                throw new Error('No code snippets available for the selected filters');
            }

            if (!response.ok) {
                throw new Error('Failed to load code snippet');
            }

            return response.json();
        })
        .then(data => {
            if (!data || typeof data !== 'object' || Array.isArray(data)) {
                throw new Error('Invalid code snippet response');
            }

            return data;
        });
}

export async function fetchCodeSnippetById(snippetId) {
    let response;

    try {
        response = await fetch(
            `/api/codesnippets/${encodeURIComponent(snippetId)}`
        );
    } catch {
        throw new Error(NETWORK_ERROR_MESSAGE);
    }

    if (response.status === 404) {
        throw new Error('Recommended code snippet is no longer available');
    }

    if (!response.ok) {
        throw new Error('Failed to load code snippet');
    }

    const data = await response.json();

    if (!data?.id || typeof data.codeText !== 'string' || !data.codeText.length) {
        throw new Error('Invalid code snippet response');
    }

    return data;
}
