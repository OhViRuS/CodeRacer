export default function getHubErrorMessage(error, fallback) {
    const message = error?.message;

    if (!message) {
        return fallback;
    }

    const hubExceptionPrefix = 'HubException: ';
    const prefixIndex = message.indexOf(hubExceptionPrefix);

    if (prefixIndex >= 0) {
        return message.slice(prefixIndex + hubExceptionPrefix.length);
    }

    return message;
}
