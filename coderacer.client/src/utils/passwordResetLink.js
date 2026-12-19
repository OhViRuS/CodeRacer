export const RESET_TOKEN_PARAM = 'reset';

// The reset link from the email looks like https://site/?reset=TOKEN.
export function getPasswordResetToken(search = window.location.search) {
    const rawToken = new URLSearchParams(search).get(RESET_TOKEN_PARAM);
    const trimmed = rawToken?.trim();

    return trimmed ? trimmed : null;
}

// The token is removed from the address bar as soon as it has been read, so it does not stay in
// the browser history or get copied along when the page address is shared.
export function clearPasswordResetTokenFromUrl() {
    const url = new URL(window.location.href);

    if (!url.searchParams.has(RESET_TOKEN_PARAM)) {
        return;
    }

    url.searchParams.delete(RESET_TOKEN_PARAM);
    const nextUrl = `${url.pathname}${url.search}${url.hash}`;

    window.history.replaceState(window.history.state, '', nextUrl);
}
