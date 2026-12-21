import { useEffect, useRef, useState } from 'react';

export default function useLobbyChatUi({ messages }) {
    const [isOpen, setIsOpen] = useState(false);
    const [readMessageIds, setReadMessageIds] = useState(() => new Set());

    const messagesRef = useRef(null);
    const inputRef = useRef(null);
    const toggleRef = useRef(null);
    const shouldAutoScrollRef = useRef(true);
    const hasOpenedRef = useRef(false);

    const unreadCount = isOpen
        ? 0
        : messages.filter(message => !message.isOwn && !readMessageIds.has(message.id)).length;

    useEffect(() => {
        const container = messagesRef.current;

        if (container && isOpen && shouldAutoScrollRef.current) {
            container.scrollTop = container.scrollHeight;
        }
    }, [messages, isOpen]);

    useEffect(() => {
        if (isOpen) {
            inputRef.current?.focus();
        } else if (hasOpenedRef.current) {
            toggleRef.current?.focus();
        }
    }, [isOpen]);

    function markMessagesRead() {
        setReadMessageIds(new Set(messages.map(message => message.id)));
    }

    function handleOpen() {
        markMessagesRead();
        shouldAutoScrollRef.current = true;
        hasOpenedRef.current = true;
        setIsOpen(true);
    }

    function handleClose() {
        markMessagesRead();
        setIsOpen(false);
    }

    function handleMessagesScroll() {
        const container = messagesRef.current;

        if (!container) {
            return;
        }

        const distanceFromBottom =
            container.scrollHeight - container.scrollTop - container.clientHeight;

        shouldAutoScrollRef.current = distanceFromBottom <= 40;
    }

    return {
        isOpen,
        unreadCount,
        messagesRef,
        inputRef,
        toggleRef,
        handleOpen,
        handleClose,
        handleMessagesScroll
    };
}
