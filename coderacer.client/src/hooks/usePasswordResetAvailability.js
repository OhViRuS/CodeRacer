import { useEffect, useState } from 'react';
import { fetchPasswordResetAvailability } from '../api/authApi';

// Waits between tries when the server cannot be asked, for example while it is waking up.
export const RETRY_DELAYS_MS = [2000, 5000, 10000];

// Asks the server whether reset emails can arrive. Until it answers, the answer is "no", so the login
// form never shows a "Forgot password?" that would lead nowhere. A failed check is tried again a few
// times; a real "no" is not.
export default function usePasswordResetAvailability() {
    const [isAvailable, setIsAvailable] = useState(false);

    useEffect(() => {
        let isCurrent = true;
        let retryTimeout;

        async function check(attempt) {
            try {
                const available = await fetchPasswordResetAvailability();
                if (isCurrent) {
                    setIsAvailable(available);
                }
            } catch {
                if (isCurrent && attempt < RETRY_DELAYS_MS.length) {
                    retryTimeout = setTimeout(() => check(attempt + 1), RETRY_DELAYS_MS[attempt]);
                }
            }
        }

        check(0);

        return () => {
            isCurrent = false;
            clearTimeout(retryTimeout);
        };
    }, []);

    return isAvailable;
}
