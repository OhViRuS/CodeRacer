import { act, fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import CloseLobbyModal from './CloseLobbyModal';
import CreateLobbyModal from './CreateLobbyModal';
import JoinLobbyModal from './JoinLobbyModal';
import Modal from './Modal';

function deferred() {
    let resolve;
    const promise = new Promise(done => {
        resolve = done;
    });
    return { promise, resolve };
}

describe('Modal', () => {
    it('renders nothing while it has never been opened', () => {
        const { container } = render(
            <Modal isOpen={false} title="Hidden" onClose={vi.fn()}>
                body
            </Modal>
        );

        expect(container).toBeEmptyDOMElement();
    });

    it('closes on the backdrop and the close button, but not on a click inside', () => {
        const onClose = vi.fn();
        render(
            <Modal isOpen title="Settings" onClose={onClose}>
                <p>Inside</p>
            </Modal>
        );

        fireEvent.click(screen.getByText('Inside'));
        expect(onClose).not.toHaveBeenCalled();

        fireEvent.click(screen.getByRole('button', { name: '✕' }));
        fireEvent.click(document.querySelector('.modal-overlay'));
        expect(onClose).toHaveBeenCalledTimes(2);
    });

    it('stays visible while fading out and is removed once the animation ends', () => {
        const { rerender, container } = render(
            <Modal isOpen title="Settings" onClose={vi.fn()}>
                body
            </Modal>
        );

        rerender(
            <Modal isOpen={false} title="Settings" onClose={vi.fn()}>
                body
            </Modal>
        );
        const overlay = container.querySelector('.modal-overlay');
        expect(overlay).toHaveClass('closing');

        // jsdom has no AnimationEvent, so React listens for the prefixed event name there.
        fireEvent(overlay, new Event('webkitAnimationEnd', { bubbles: true }));
        expect(container).toBeEmptyDOMElement();
    });
});

describe('CloseLobbyModal', () => {
    it('confirms and closes', () => {
        const onConfirm = vi.fn();
        const onClose = vi.fn();
        render(<CloseLobbyModal isOpen onClose={onClose} onConfirm={onConfirm} />);

        fireEvent.click(screen.getByRole('button', { name: 'Close Lobby' }));

        expect(onConfirm).toHaveBeenCalledTimes(1);
        expect(onClose).toHaveBeenCalledTimes(1);
    });

    it('cancels without confirming', () => {
        const onConfirm = vi.fn();
        render(<CloseLobbyModal isOpen onClose={vi.fn()} onConfirm={onConfirm} />);

        fireEvent.click(screen.getByRole('button', { name: 'Cancel' }));

        expect(onConfirm).not.toHaveBeenCalled();
    });
});

describe('CreateLobbyModal', () => {
    function renderCreate(props = {}) {
        const onCreate = vi.fn().mockResolvedValue(true);
        const onClose = vi.fn();
        const view = render(
            <CreateLobbyModal isOpen onClose={onClose} onCreate={onCreate} {...props} />
        );
        return { ...view, onCreate, onClose };
    }

    const nameInput = () => screen.getByPlaceholderText('Enter your name');

    it('creates a lobby with the trimmed name and closes', async () => {
        const { onCreate, onClose } = renderCreate();

        fireEvent.change(nameInput(), { target: { value: '  ana  ' } });
        await act(async () => fireEvent.click(screen.getByRole('button', { name: 'Create' })));

        expect(onCreate).toHaveBeenCalledWith('ana');
        expect(onClose).toHaveBeenCalledTimes(1);
    });

    it('also submits with Enter', async () => {
        const { onCreate } = renderCreate();

        fireEvent.change(nameInput(), { target: { value: 'ana' } });
        await act(async () => fireEvent.keyDown(nameInput(), { key: 'Enter' }));

        expect(onCreate).toHaveBeenCalledWith('ana');
    });

    it('asks for a name instead of creating a lobby', async () => {
        const { onCreate } = renderCreate();

        await act(async () => fireEvent.click(screen.getByRole('button', { name: 'Create' })));

        expect(onCreate).not.toHaveBeenCalled();
        expect(screen.getByText('Name cannot be empty. Please enter a name.')).toBeInTheDocument();
    });

    it('stays open and shows the server error when creating fails', async () => {
        const { onCreate, onClose, rerender } = renderCreate();
        onCreate.mockResolvedValue(false);

        fireEvent.change(nameInput(), { target: { value: 'ana' } });
        await act(async () => fireEvent.click(screen.getByRole('button', { name: 'Create' })));
        rerender(
            <CreateLobbyModal
                isOpen
                onClose={onClose}
                onCreate={onCreate}
                serverError="Not connected to the race server."
            />
        );

        expect(onClose).not.toHaveBeenCalled();
        expect(screen.getByText('Not connected to the race server.')).toBeInTheDocument();
    });

    it('waits for the connection and creates the lobby once connected', async () => {
        const { onCreate, onClose, rerender } = renderCreate({ isConnected: false });

        fireEvent.change(nameInput(), { target: { value: 'ana' } });
        await act(async () => fireEvent.click(screen.getByRole('button', { name: 'Create' })));

        expect(onCreate).not.toHaveBeenCalled();
        expect(screen.getByRole('button', { name: 'Connecting...' })).toBeDisabled();

        await act(async () => {
            rerender(<CreateLobbyModal isOpen onClose={onClose} onCreate={onCreate} isConnected />);
        });

        expect(onCreate).toHaveBeenCalledWith('ana');
        expect(onClose).toHaveBeenCalledTimes(1);
    });

    it('cannot be cancelled while the request is running', async () => {
        const request = deferred();
        const { onCreate, onClose } = renderCreate();
        onCreate.mockReturnValue(request.promise);

        fireEvent.change(nameInput(), { target: { value: 'ana' } });
        await act(async () => fireEvent.click(screen.getByRole('button', { name: 'Create' })));

        expect(screen.getByRole('button', { name: 'Creating...' })).toBeDisabled();
        expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled();

        await act(async () => request.resolve(true));
        expect(onClose).toHaveBeenCalledTimes(1);
    });

    it('starts empty when opened again', () => {
        const { rerender, onCreate, onClose } = renderCreate();
        fireEvent.change(nameInput(), { target: { value: 'ana' } });

        rerender(<CreateLobbyModal isOpen={false} onClose={onClose} onCreate={onCreate} />);
        rerender(<CreateLobbyModal isOpen onClose={onClose} onCreate={onCreate} />);

        expect(nameInput()).toHaveValue('');
    });
});

describe('JoinLobbyModal', () => {
    function renderJoin(props = {}) {
        const onJoin = vi.fn().mockResolvedValue(true);
        const onClose = vi.fn();
        const view = render(<JoinLobbyModal isOpen onClose={onClose} onJoin={onJoin} {...props} />);
        return { ...view, onJoin, onClose };
    }

    const lobbyInput = () => screen.getByPlaceholderText('Enter lobby ID or invite link');
    const clickJoin = () =>
        act(async () => fireEvent.click(screen.getByRole('button', { name: 'Join' })));

    it('joins as a guest with the lobby id and name', async () => {
        const { onJoin, onClose } = renderJoin();

        fireEvent.change(lobbyInput(), { target: { value: ' ABC123 ' } });
        fireEvent.change(screen.getByPlaceholderText('Enter your name'), {
            target: { value: ' ben ' }
        });
        await clickJoin();

        expect(onJoin).toHaveBeenCalledWith('ABC123', 'ben');
        expect(onClose).toHaveBeenCalledTimes(1);
    });

    it('uses the account name for a signed-in player and hides the name field', async () => {
        const { onJoin } = renderJoin({ userName: 'ana' });

        expect(screen.queryByPlaceholderText('Enter your name')).not.toBeInTheDocument();

        fireEvent.change(lobbyInput(), { target: { value: 'ABC123' } });
        await clickJoin();

        expect(onJoin).toHaveBeenCalledWith('ABC123', 'ana');
    });

    it('accepts a pasted invite link', async () => {
        const { onJoin } = renderJoin({ userName: 'ana' });

        fireEvent.change(lobbyInput(), {
            target: { value: 'https://localhost:7161/?lobby=XYZ789' }
        });
        await clickJoin();

        expect(onJoin).toHaveBeenCalledWith('XYZ789', 'ana');
    });

    it('asks for a lobby id first, then for a name', async () => {
        const { onJoin } = renderJoin();

        await clickJoin();
        expect(
            screen.getByText('Lobby ID cannot be empty. Please enter a lobby ID.')
        ).toBeInTheDocument();

        fireEvent.change(lobbyInput(), { target: { value: 'ABC123' } });
        await clickJoin();
        expect(screen.getByText('Name cannot be empty. Please enter a name.')).toBeInTheDocument();

        expect(onJoin).not.toHaveBeenCalled();
    });

    it('pre-fills an invited lobby and explains the guest choice', () => {
        renderJoin({ initialLobbyId: 'INV123', isInvite: true });

        expect(lobbyInput()).toHaveValue('INV123');
        expect(
            screen.getByText(/Enter a guest name to join this lobby, or cancel to log in/)
        ).toBeInTheDocument();
    });

    it('stays open when joining fails', async () => {
        const { onJoin, onClose } = renderJoin({ userName: 'ana', serverError: 'Lobby is full.' });
        onJoin.mockResolvedValue(false);

        fireEvent.change(lobbyInput(), { target: { value: 'ABC123' } });
        await clickJoin();

        expect(onClose).not.toHaveBeenCalled();
        expect(screen.getByText('Lobby is full.')).toBeInTheDocument();
    });

    it('waits for the connection before joining', async () => {
        const { onJoin, onClose, rerender } = renderJoin({ userName: 'ana', isConnected: false });

        fireEvent.change(lobbyInput(), { target: { value: 'ABC123' } });
        await clickJoin();
        expect(screen.getByRole('button', { name: 'Connecting...' })).toBeDisabled();
        expect(onJoin).not.toHaveBeenCalled();

        await act(async () => {
            rerender(
                <JoinLobbyModal
                    isOpen
                    onClose={onClose}
                    onJoin={onJoin}
                    userName="ana"
                    isConnected
                />
            );
        });

        expect(onJoin).toHaveBeenCalledWith('ABC123', 'ana');
    });

    it('drops a queued join when cancelled', async () => {
        const { onJoin, onClose, rerender } = renderJoin({ userName: 'ana', isConnected: false });

        fireEvent.change(lobbyInput(), { target: { value: 'ABC123' } });
        await clickJoin();
        fireEvent.click(screen.getByRole('button', { name: 'Cancel' }));
        expect(onClose).toHaveBeenCalledTimes(1);

        await act(async () => {
            rerender(
                <JoinLobbyModal
                    isOpen={false}
                    onClose={onClose}
                    onJoin={onJoin}
                    userName="ana"
                    isConnected
                />
            );
        });

        expect(onJoin).not.toHaveBeenCalled();
    });
});
