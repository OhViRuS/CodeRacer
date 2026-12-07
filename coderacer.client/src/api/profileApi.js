import {
    createResponseError,
    NETWORK_ERROR_MESSAGE
} from './apiErrors';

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
