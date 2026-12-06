import { useState } from 'react';
import Modal from './Modal';

function JoinLobbyModal({
    isOpen,
    onClose,
    onJoin,
    userName,
    serverError
}) {
    const [lobbyId, setLobbyId] = useState('');
    const [name, setName] = useState('');
    const [error, setError] = useState('');
    const [isSubmitting, setIsSubmitting] = useState(false);

    async function handleSubmit() {
        if (isSubmitting) {
            return;
        }

        const trimmedId = lobbyId.trim();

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
        setIsSubmitting(true);

        try {
            const joined = await onJoin(trimmedId, playerName);

            if (!joined) {
                return;
            }

            setLobbyId('');
            setName('');
            setError('');
            onClose();
        } finally {
            setIsSubmitting(false);
        }
    }

    function handleClose() {
        setLobbyId('');
        setName('');
        setError('');
        onClose();
    }

    return (
        <Modal
            isOpen={isOpen}
            title="Join Lobby"
            onClose={handleClose}
        >
            {(error || serverError) && (
                <div className="modal-error">
                    {error || serverError}
                </div>
            )}

            <input
                type="text"
                placeholder="Enter lobby ID"
                value={lobbyId}
                onChange={(e) => setLobbyId(e.target.value)}
                onKeyDown={(e) => {
                    if (e.key === 'Enter' && !isSubmitting) {
                        void handleSubmit();
                    }
                }}
                disabled={isSubmitting}
                autoFocus
            />

            {!userName && (
                <input
                    type="text"
                    placeholder="Enter your name"
                    maxLength={50}
                    value={name}
                    onChange={(e) => setName(e.target.value)}
                    onKeyDown={(e) => {
                        if (e.key === 'Enter' && !isSubmitting) {
                            void handleSubmit();
                        }
                    }}
                    disabled={isSubmitting}
                />
            )}

            <div className="modal-actions">
                <button
                    className="btn-primary"
                    onClick={handleSubmit}
                    disabled={isSubmitting}
                >
                    Join
                </button>

                <button
                    className="btn-secondary"
                    onClick={handleClose}
                    disabled={isSubmitting}
                >
                    Cancel
                </button>
            </div>
        </Modal>
    );
}

export default JoinLobbyModal;
