import { useEffect, useState } from 'react';
import { mergePlayerProgress, sortStandings } from '../utils/raceStandings';

export const SAVE_FALLBACK_MS = 2000;

// The multiplayer rules for the results screen and for saving:
// - standings: the players with their live progress, in finishing / progress order;
// - shown WPM: the server's (rounded) once it has confirmed this player finished, otherwise the
//   player's own; once the fallback below has fired the own WPM is kept, so the number shown
//   and the number saved never differ;
// - ready to save: right away outside multiplayer; in multiplayer once the server confirmed the
//   finish, or SAVE_FALLBACK_MS after finishing if that confirmation never arrives.
function useMultiplayerResult({
    isMultiplayer,
    players = [],
    playerProgress = {},
    finishedLobby = null,
    connectionId,
    isCompleted,
    localWpm
}) {
    const [saveFallbackReady, setSaveFallbackReady] = useState(false);

    const standings = sortStandings(
        mergePlayerProgress(
            finishedLobby?.players ?? players,
            playerProgress,
            Boolean(finishedLobby)
        )
    );

    const currentPlayer = standings.find(player => player.connectionId === connectionId);
    const isConfirmedFinished = Boolean(currentPlayer?.isFinished);

    useEffect(() => {
        if (!isCompleted || !isMultiplayer || isConfirmedFinished) {
            return;
        }

        const timeout = setTimeout(() => {
            setSaveFallbackReady(true);
        }, SAVE_FALLBACK_MS);

        return () => clearTimeout(timeout);
    }, [isCompleted, isMultiplayer, isConfirmedFinished]);

    const useServerWpm =
        isMultiplayer && isConfirmedFinished && !saveFallbackReady && currentPlayer?.wpm != null;

    return {
        standings,
        displayedWpm: useServerWpm ? Math.round(currentPlayer.wpm) : localWpm,
        isReadyToSave: isCompleted && (!isMultiplayer || isConfirmedFinished || saveFallbackReady),
        resetSaveFallback: () => setSaveFallbackReady(false)
    };
}

export default useMultiplayerResult;
