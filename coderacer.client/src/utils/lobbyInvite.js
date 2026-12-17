export const LOBBY_INVITE_PARAM = 'lobby';

export function getInvitedLobbyId(search = window.location.search) {
    const rawLobbyId = new URLSearchParams(search).get(LOBBY_INVITE_PARAM);
    const trimmed = rawLobbyId?.trim();

    return trimmed ? trimmed : null;
}

export function buildLobbyInviteUrl(lobbyId, href = window.location.href) {
    const url = new URL(href);
    url.searchParams.set(LOBBY_INVITE_PARAM, lobbyId);
    url.hash = '';

    return url.toString();
}

export function clearInvitedLobbyIdFromUrl() {
    const url = new URL(window.location.href);

    if (!url.searchParams.has(LOBBY_INVITE_PARAM)) {
        return;
    }

    url.searchParams.delete(LOBBY_INVITE_PARAM);
    const nextUrl = `${url.pathname}${url.search}${url.hash}`;

    window.history.replaceState(window.history.state, '', nextUrl);
}

export function extractLobbyIdFromInput(value) {
    const trimmed = value.trim();

    if (!trimmed) {
        return '';
    }

    try {
        const parsed = new URL(trimmed);
        const invitedId = getInvitedLobbyId(parsed.search);

        if (invitedId) {
            return invitedId;
        }
    } catch {
        // Plain lobby ID rather than a full URL.
    }

    return trimmed;
}

export async function copyTextToClipboard(text) {
    if (navigator.clipboard?.writeText) {
        try {
            await navigator.clipboard.writeText(text);
            return true;
        } catch {
            // Fall through to legacy copy path.
        }
    }

    try {
        const textarea = document.createElement('textarea');
        textarea.value = text;
        textarea.setAttribute('readonly', '');
        textarea.style.position = 'fixed';
        textarea.style.opacity = '0';
        textarea.style.pointerEvents = 'none';

        document.body.appendChild(textarea);
        textarea.select();
        const copied = document.execCommand('copy');
        document.body.removeChild(textarea);

        return copied;
    } catch {
        return false;
    }
}
