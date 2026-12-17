// Combines the lobby's players with their latest live progress, unless the race has finished:
// then the server's final lobby already holds every player's final figures.
export function mergePlayerProgress(players, playerProgress, isFinished) {
    if (isFinished) {
        return players;
    }

    return players.map(player => {
        const progress = playerProgress[player.connectionId];

        return progress ? { ...player, ...progress } : player;
    });
}

// Finished players first, in the order they finished; everyone else by progress, highest first.
export function sortStandings(players) {
    return players.slice().sort((a, b) => {
        if (a.finishedAt && b.finishedAt) {
            return new Date(a.finishedAt) - new Date(b.finishedAt);
        }

        if (a.finishedAt) return -1;
        if (b.finishedAt) return 1;

        return b.progressPercentage - a.progressPercentage;
    });
}
