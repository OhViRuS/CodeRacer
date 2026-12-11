import {
    createResponseError,
    NETWORK_ERROR_MESSAGE
} from './apiErrors';

export async function fetchRecommendations(token, limit = 3) {
    let response;

    try {
        response = await fetch(`/api/recommendations?limit=${limit}`, {
            headers: {
                Authorization: `Bearer ${token}`
            }
        });
    } catch {
        throw new Error(NETWORK_ERROR_MESSAGE);
    }

    if (!response.ok) {
        throw await createResponseError(
            response,
            'Failed to load recommendations'
        );
    }

    const data = await response.json();

    if (!Array.isArray(data)) {
        throw new Error('Invalid recommendations response');
    }

    return data;
}
