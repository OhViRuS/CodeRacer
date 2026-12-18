import { useEffect, useRef, useState } from 'react';
import { fetchMyProfile } from '../api/profileApi';

// Loads the signed-in player's profile. Without a token there is nothing to show, so
// onClose is called; an expired session (401) ends the session and closes the profile.
// Other errors are returned for the panel to show.
function useProfile(token, { onSessionExpired, onClose }) {
    const [profile, setProfile] = useState(null);
    const [error, setError] = useState(null);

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
        if (!token) {
            onCloseRef.current?.();
            return;
        }

        let cancelled = false;

        fetchMyProfile(token)
            .then(data => {
                if (!cancelled) {
                    setProfile(data);
                    setError(null);
                }
            })
            .catch(fetchError => {
                if (cancelled) {
                    return;
                }
                if (fetchError.status === 401) {
                    onSessionExpiredRef.current?.();
                    onCloseRef.current?.();
                    return;
                }
                setError(fetchError.message);
            });

        return () => {
            cancelled = true;
        };
    }, [token]);

    return { profile, error };
}

export default useProfile;
