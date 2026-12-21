import { useEffect, useState } from 'react';
import { fetchPasswordResetAvailability } from '../api/authApi';

// Asks the server once whether reset emails can arrive. Until it answers, the answer is "no",
// so the login form never shows a "Forgot password?" that would lead nowhere.
export default function usePasswordResetAvailability() {
    const [isAvailable, setIsAvailable] = useState(false);

    useEffect(() => {
        let isCurrent = true;

        fetchPasswordResetAvailability().then(available => {
            if (isCurrent) {
                setIsAvailable(available);
            }
        });

        return () => {
            isCurrent = false;
        };
    }, []);

    return isAvailable;
}
