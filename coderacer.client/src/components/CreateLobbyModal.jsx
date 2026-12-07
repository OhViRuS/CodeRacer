import { useState } from 'react';
import Modal from './Modal';

function CreateLobbyModal({
    isOpen,
    onClose,
    onCreate,
    serverError
}) {
    const [name, setName] = useState('');
    const [error, setError] = useState('');
    const [isSubmitting, setIsSubmitting] = useState(false);

    async function handleSubmit() {
        if (isSubmitting) {
            return;
        }

        const trimmed = name.trim();

        if (!trimmed) {
            setError('Name cannot be empty. Please enter a name.');
            return;
        }

        setError('');
        setIsSubmitting(true);

        try {
            const created = await onCreate(trimmed);

            if (!created) {
                return;
            }

            setName('');
            setError('');
            onClose();
        } finally {
            setIsSubmitting(false);
        }
    }

    function handleClose() {
        setName('');
        setError('');
        onClose();
    }

    return (
        <Modal
            isOpen={isOpen}
            title="Create Lobby"
            onClose={handleClose}
        >
            {(error || serverError) && (
                <div className="modal-error">
                    {error || serverError}
                </div>
            )}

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
                autoFocus
            />

            <div className="modal-actions">
                <button
                    className="btn-primary"
                    onClick={handleSubmit}
                    disabled={isSubmitting}
                >
                    Create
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

export default CreateLobbyModal;
