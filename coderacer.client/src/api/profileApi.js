import { createResponseError, NETWORK_ERROR_MESSAGE } from './apiErrors';

export async function fetchMyProfile(token) {
    let response;

    try {
        response = await fetch('/api/users/me/profile', {
            headers: {
                Authorization: `Bearer ${token}`
            }
        });
    } catch {
        throw new Error(NETWORK_ERROR_MESSAGE);
    }

    if (!response.ok) {
        throw await createResponseError(response, 'Failed to load profile');
    }

    return response.json();
}

export async function fetchPublicProfile(userId) {
    let response;

    try {
        response = await fetch(`/api/users/${encodeURIComponent(userId)}/profile`);
    } catch {
        throw new Error(NETWORK_ERROR_MESSAGE);
    }

    if (!response.ok) {
        throw await createResponseError(response, 'Failed to load player profile');
    }

    return response.json();
}

export async function searchPublicProfiles(query, limit = 10) {
    const trimmed = query.trim();
    if (!trimmed) {
        return [];
    }

    let response;

    try {
        const params = new URLSearchParams({
            query: trimmed,
            limit: String(limit)
        });
        response = await fetch(`/api/users/search?${params.toString()}`);
    } catch {
        throw new Error(NETWORK_ERROR_MESSAGE);
    }

    if (!response.ok) {
        throw await createResponseError(response, 'Failed to search players');
    }

    return response.json();
}
