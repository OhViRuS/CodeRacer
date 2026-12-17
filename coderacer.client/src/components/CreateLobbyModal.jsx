import { useState } from 'react';
import Modal from './Modal';
import useQueuedAction from '../hooks/useQueuedAction';

function CreateLobbyModal({ isOpen, onClose, onCreate, serverError, isConnected = true }) {
    const [name, setName] = useState('');
    const [wasOpen, setWasOpen] = useState(isOpen);
    const [error, setError] = useState('');

    if (isOpen !== wasOpen) {
        setWasOpen(isOpen);

        if (isOpen) {
            setName('');
            setError('');
        }
    }

    const { run, cancel, isWaitingForConnection, isBusy, isInFlight } = useQueuedAction({
        isActive: isOpen,
        isConnected,
        action: playerName => onCreate(playerName),
        onSuccess: () => {
            setName('');
            setError('');
            onClose();
        }
    });

    async function handleSubmit() {
        if (isBusy) {
            return;
        }

        const trimmed = name.trim();

        if (!trimmed) {
            setError('Name cannot be empty. Please enter a name.');
            return;
        }

        setError('');
        await run(trimmed);
    }

    function handleClose() {
        if (isInFlight) {
            return;
        }

        cancel();
        setName('');
        setError('');
        onClose();
    }

    const submitLabel = isWaitingForConnection
        ? 'Connecting...'
        : isBusy
          ? 'Creating...'
          : 'Create';

    return (
        <Modal isOpen={isOpen} title="Create Lobby" onClose={handleClose}>
            {(error || serverError) && <div className="modal-error">{error || serverError}</div>}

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
                autoFocus
            />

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

export default CreateLobbyModal;
