import { useEffect, useRef } from 'react';
import { updateProgress } from '../api/raceHubApi';

export const PROGRESS_THROTTLE_MS = 150;

// Sends the player's typed text to the race hub during a multiplayer race.
// While typing, at most one update goes out every PROGRESS_THROTTLE_MS (with the latest text);
// the finished text is sent right away, so the server can confirm the finish without delay.
// Updates are best-effort: a failed send is ignored, the next one carries the newer text.
// Returns send(typedText); it does nothing when there is no connection.
function useRaceProgressSender(connection, snippetText) {
    const timeoutRef = useRef(null);
    const pendingTextRef = useRef('');

    useEffect(() => {
        return () => {
            if (timeoutRef.current !== null) {
                clearTimeout(timeoutRef.current);
                timeoutRef.current = null;
            }
        };
    }, []);

    function sendNow(text) {
        void updateProgress(connection, text).catch(() => {
            // Progress updates are best-effort.
        });
    }

    function send(typedText) {
        if (!connection) {
            return;
        }

        pendingTextRef.current = typedText;

        if (typedText === snippetText) {
            if (timeoutRef.current !== null) {
                clearTimeout(timeoutRef.current);
                timeoutRef.current = null;
            }

            sendNow(typedText);
            return;
        }

        if (timeoutRef.current !== null) {
            return;
        }

        timeoutRef.current = setTimeout(() => {
            timeoutRef.current = null;
            sendNow(pendingTextRef.current);
        }, PROGRESS_THROTTLE_MS);
    }

    return send;
}

export default useRaceProgressSender;
