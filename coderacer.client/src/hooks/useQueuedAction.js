import { useEffect, useRef, useState } from 'react';

// Queues a modal submission while SignalR is still connecting and runs it once connected.
export default function useQueuedAction({ isOpen, isConnected, action, onSuccess }) {
    const [phase, setPhase] = useState('idle');
    const [pendingPayload, setPendingPayload] = useState(null);
    const [wasOpen, setWasOpen] = useState(isOpen);

    const submittedPendingRef = useRef(null);
    const isOpenRef = useRef(isOpen);
    const actionRef = useRef(action);
    const onSuccessRef = useRef(onSuccess);

    if (isOpen !== wasOpen) {
        setWasOpen(isOpen);

        if (isOpen) {
            setPhase('idle');
            setPendingPayload(null);
        }
    }

    if (isOpen && isConnected && phase === 'waiting' && pendingPayload !== null) {
        setPhase('in_flight');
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
        if (!isOpen || phase !== 'in_flight' || pendingPayload === null) {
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
                    setPhase('idle');
                }
            });
    }, [isOpen, phase, pendingPayload]);

    async function run(payload) {
        if (phase !== 'idle') {
            return;
        }

        if (!isConnected) {
            setPendingPayload(payload);
            setPhase('waiting');
            return;
        }

        setPhase('in_flight');

        try {
            const succeeded = await action(payload);

            if (succeeded && isOpenRef.current) {
                onSuccess();
            }
        } finally {
            setPhase('idle');
        }
    }

    function cancel() {
        if (phase === 'in_flight') {
            return;
        }

        setPendingPayload(null);
        setPhase('idle');
        submittedPendingRef.current = null;
    }

    return {
        run,
        cancel,
        isWaitingForConnection: phase === 'waiting',
        isBusy: phase !== 'idle',
        isInFlight: phase === 'in_flight'
    };
}
