import { useState } from 'react';
import Modal from './Modal';
import useQueuedAction from '../hooks/useQueuedAction';
import { extractLobbyIdFromInput } from '../utils/lobbyInvite';

function JoinLobbyModal({
    isOpen,
    onClose,
    onJoin,
    userName,
    serverError,
    initialLobbyId = '',
    isInvite = false,
    isConnected = true
}) {
    const [lobbyId, setLobbyId] = useState(initialLobbyId);
    const [wasOpen, setWasOpen] = useState(isOpen);
    const [name, setName] = useState('');
    const [error, setError] = useState('');

    if (isOpen !== wasOpen) {
        setWasOpen(isOpen);

        if (isOpen) {
            setLobbyId(initialLobbyId);
            setName('');
            setError('');
        }
    }

    const { run, cancel, isWaitingForConnection, isBusy, isInFlight } = useQueuedAction({
        isActive: isOpen,
        isConnected,
        action: ({ lobbyId: targetLobbyId, playerName }) => onJoin(targetLobbyId, playerName),
        onSuccess: () => {
            setLobbyId('');
            setName('');
            setError('');
            onClose();
        }
    });

    async function handleSubmit() {
        if (isBusy) {
            return;
        }

        const trimmedId = extractLobbyIdFromInput(lobbyId);

        if (!trimmedId) {
            setError('Lobby ID cannot be empty. Please enter a lobby ID.');
            return;
        }

        const playerName = userName ?? name.trim();

        if (!playerName) {
            setError('Name cannot be empty. Please enter a name.');
            return;
        }

        setError('');
        await run({ lobbyId: trimmedId, playerName });
    }

    function handleClose() {
        if (isInFlight) {
            return;
        }

        cancel();
        setError('');
        onClose();
    }

    const focusNameInput = isInvite && !userName;
    const submitLabel = isWaitingForConnection ? 'Connecting...' : isBusy ? 'Joining...' : 'Join';

    return (
        <Modal isOpen={isOpen} title="Join Lobby" onClose={handleClose}>
            {isInvite && !userName && (
                <p className="modal-hint">
                    Enter a guest name to join this lobby, or cancel to log in with your account
                    first.
                </p>
            )}

            {(error || serverError) && <div className="modal-error">{error || serverError}</div>}

            <input
                type="text"
                placeholder="Enter lobby ID or invite link"
                value={lobbyId}
                onChange={e => setLobbyId(e.target.value)}
                onKeyDown={e => {
                    if (e.key === 'Enter' && !isBusy) {
                        void handleSubmit();
                    }
                }}
                disabled={isBusy}
                autoFocus={!focusNameInput}
            />

            {!userName && (
                <input
                    type="text"
                    placeholder="Enter your name"
                    maxLength={50}
                    value={name}
                    onChange={e => setName(e.target.value)}
                    onKeyDown={e => {
                        if (e.key === 'Enter' && !isBusy) {
                            void handleSubmit();
                        }
                    }}
                    disabled={isBusy}
                    autoFocus={focusNameInput}
                />
            )}

            <div className="modal-actions">
                <button className="btn-primary" onClick={handleSubmit} disabled={isBusy}>
                    {submitLabel}
                </button>

                <button className="btn-secondary" onClick={handleClose} disabled={isInFlight}>
                    Cancel
                </button>
            </div>
        </Modal>
    );
}

export default JoinLobbyModal;
