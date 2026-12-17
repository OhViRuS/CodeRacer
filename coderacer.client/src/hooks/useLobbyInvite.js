import { useEffect, useRef, useState } from 'react';
import {
    buildLobbyInviteUrl,
    clearInvitedLobbyIdFromUrl,
    copyTextToClipboard,
    getInvitedLobbyId
} from '../utils/lobbyInvite';

// Manages ?lobby= invitation links: auto-joining signed-in users, prompting guests,
// retrying/cancelling failed joins, and copying invite links with timed feedback.
export default function useLobbyInvite({
    lobby,
    user,
    isSessionLoading,
    isAuthenticating,
    isRaceConnected,
    joinLobby,
    clearError
}) {
    const [invitedLobbyId, setInvitedLobbyId] = useState(() => getInvitedLobbyId());
    const [inviteAutoJoinPhase, setInviteAutoJoinPhase] = useState('idle');
    const [invitePromptDismissed, setInvitePromptDismissed] = useState(false);
    const [prevUserId, setPrevUserId] = useState(user?.id ?? null);
    const [copiedLobbyId, setCopiedLobbyId] = useState(null);

    const autoJoinRunningRef = useRef(false);
    const copyFeedbackTimeoutRef = useRef(null);

    const currentUserId = user?.id ?? null;

    if (currentUserId !== prevUserId) {
        setPrevUserId(currentUserId);

        if (inviteAutoJoinPhase === 'failed') {
            setInviteAutoJoinPhase('idle');
        }
    }

    if (
        invitedLobbyId &&
        !lobby &&
        user &&
        !isSessionLoading &&
        !isAuthenticating &&
        isRaceConnected &&
        inviteAutoJoinPhase === 'idle'
    ) {
        setInviteAutoJoinPhase('in_flight');
    }

    useEffect(() => {
        if (
            inviteAutoJoinPhase !== 'in_flight' ||
            !invitedLobbyId ||
            !user ||
            autoJoinRunningRef.current
        ) {
            return;
        }

        autoJoinRunningRef.current = true;

        void joinLobby(invitedLobbyId, user.userName)
            .then(joined => {
                if (joined) {
                    clearInvitedLobbyIdFromUrl();
                    setInvitedLobbyId(null);
                    setInviteAutoJoinPhase('idle');
                } else {
                    setInviteAutoJoinPhase('failed');
                }
            })
            .finally(() => {
                autoJoinRunningRef.current = false;
            });
    }, [inviteAutoJoinPhase, invitedLobbyId, joinLobby, user]);

    useEffect(() => {
        return () => {
            if (copyFeedbackTimeoutRef.current !== null) {
                clearTimeout(copyFeedbackTimeoutRef.current);
            }
        };
    }, []);

    function clearPendingInvite() {
        setInvitedLobbyId(null);
        setInviteAutoJoinPhase('idle');
        setInvitePromptDismissed(false);
        clearInvitedLobbyIdFromUrl();
    }

    function retryInviteJoin() {
        clearError();
        setInviteAutoJoinPhase('idle');
    }

    function cancelInviteJoin() {
        clearError();
        clearPendingInvite();
    }

    function dismissGuestInvitePrompt(hadError) {
        if (hadError) {
            clearPendingInvite();
        } else {
            setInvitePromptDismissed(true);
        }
    }

    async function joinWithInviteCleanup(lobbyId, playerName) {
        const joined = await joinLobby(lobbyId, playerName);

        if (joined) {
            clearPendingInvite();
        }

        return joined;
    }

    async function copyInviteLink(lobbyId) {
        const copied = await copyTextToClipboard(buildLobbyInviteUrl(lobbyId));

        if (!copied) {
            return;
        }

        setCopiedLobbyId(lobbyId);

        if (copyFeedbackTimeoutRef.current !== null) {
            clearTimeout(copyFeedbackTimeoutRef.current);
        }

        copyFeedbackTimeoutRef.current = setTimeout(() => {
            setCopiedLobbyId(null);
            copyFeedbackTimeoutRef.current = null;
        }, 2000);
    }

    const shouldPromptGuestInvite = Boolean(
        invitedLobbyId &&
        !invitePromptDismissed &&
        !lobby &&
        !user &&
        !isSessionLoading &&
        !isAuthenticating
    );

    const isPreparingInviteJoin = Boolean(
        invitedLobbyId && !lobby && ((!invitePromptDismissed && isSessionLoading) || Boolean(user))
    );

    return {
        invitedLobbyId,
        shouldPromptGuestInvite,
        isPreparingInviteJoin,
        isInviteJoinInFlight: inviteAutoJoinPhase === 'in_flight',
        isInviteJoinFailed: inviteAutoJoinPhase === 'failed',
        isLinkCopied: Boolean(lobby && copiedLobbyId === lobby.id),
        clearPendingInvite,
        retryInviteJoin,
        cancelInviteJoin,
        dismissGuestInvitePrompt,
        joinWithInviteCleanup,
        copyInviteLink
    };
}
