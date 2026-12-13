import { useEffect, useRef, useState } from 'react';

// Queues a modal submission while SignalR is still connecting and runs it once connected.
export default function useQueuedAction({ isOpen, isConnected, action, onSuccess }) {
    const [isSubmitting, setIsSubmitting] = useState(false);
    const [pendingPayload, setPendingPayload] = useState(null);
    const [wasOpen, setWasOpen] = useState(isOpen);

    const submittedPendingRef = useRef(null);
    const isOpenRef = useRef(isOpen);
    const actionRef = useRef(action);
    const onSuccessRef = useRef(onSuccess);

    if (isOpen !== wasOpen) {
        setWasOpen(isOpen);

        if (isOpen) {
            setPendingPayload(null);
        }
    }

    useEffect(() => {
        isOpenRef.current = isOpen;

        if (!isOpen) {
            submittedPendingRef.current = null;
        }
    }, [isOpen]);

    useEffect(() => {
        actionRef.current = action;
    }, [action]);

    useEffect(() => {
        onSuccessRef.current = onSuccess;
    }, [onSuccess]);

    useEffect(() => {
        if (!isOpen || !isConnected || pendingPayload === null) {
            return;
        }

        if (submittedPendingRef.current === pendingPayload) {
            return;
        }

        const payload = pendingPayload;
        submittedPendingRef.current = payload;

        void actionRef
            .current(payload)
            .then(succeeded => {
                if (submittedPendingRef.current !== payload || !isOpenRef.current) {
                    return;
                }

                if (succeeded) {
                    onSuccessRef.current();
                }
            })
            .finally(() => {
                if (submittedPendingRef.current === payload) {
                    submittedPendingRef.current = null;
                    setPendingPayload(null);
                }
            });
    }, [isOpen, isConnected, pendingPayload]);

    async function run(payload) {
        if (isSubmitting || pendingPayload !== null) {
            return;
        }

        if (!isConnected) {
            setPendingPayload(payload);
            return;
        }

        setIsSubmitting(true);

        try {
            const succeeded = await action(payload);

            if (succeeded && isOpenRef.current) {
                onSuccess();
            }
        } finally {
            setIsSubmitting(false);
        }
    }

    function cancel() {
        setPendingPayload(null);
        submittedPendingRef.current = null;
    }

    return {
        run,
        cancel,
        isWaitingForConnection: pendingPayload !== null && !isConnected,
        isBusy: isSubmitting || pendingPayload !== null,
        isInFlight: isSubmitting || (pendingPayload !== null && isConnected)
    };
}
