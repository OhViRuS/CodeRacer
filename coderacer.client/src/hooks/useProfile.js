import { useEffect, useRef, useState } from 'react';
import { fetchMyProfile, fetchPublicProfile } from '../api/profileApi';

// Loads either another player's public profile (when userId is given) or the signed-in player's
// own profile (using token). For own profile without a token there is nothing to show, so onClose
// is called; an expired session (401) ends the session and closes the profile.
function useProfile(token, { userId = null, onSessionExpired, onClose } = {}) {
    const requestKey = userId ? `user:${userId}` : token ? `me:${token}` : null;
    const [result, setResult] = useState({ key: null, profile: null, error: null });

    // Refs, so a parent passing new callback functions does not reload the profile.
    const onSessionExpiredRef = useRef(onSessionExpired);
    const onCloseRef = useRef(onClose);

    useEffect(() => {
        onSessionExpiredRef.current = onSessionExpired;
    }, [onSessionExpired]);

    useEffect(() => {
        onCloseRef.current = onClose;
    }, [onClose]);

    useEffect(() => {
        if (!userId && !token) {
            onCloseRef.current?.();
            return;
        }

        let cancelled = false;
        const load = userId ? fetchPublicProfile(userId) : fetchMyProfile(token);

        load.then(data => {
            if (!cancelled) {
                setResult({ key: requestKey, profile: data, error: null });
            }
        }).catch(fetchError => {
            if (cancelled) {
                return;
            }
            if (!userId && fetchError.status === 401) {
                onSessionExpiredRef.current?.();
                onCloseRef.current?.();
                return;
            }
            setResult({ key: requestKey, profile: null, error: fetchError.message });
        });

        return () => {
            cancelled = true;
        };
    }, [token, userId, requestKey]);

    const isCurrent = result.key === requestKey;
    return {
        profile: isCurrent ? result.profile : null,
        error: isCurrent ? result.error : null
    };
}

export default useProfile;
