import { useEffect, useRef, useState } from 'react';

// Queues an action while SignalR is still connecting and runs it once connected.
export default function useQueuedAction({ isActive = true, isConnected, action, onSuccess }) {
    const [phase, setPhase] = useState('idle');
    const [pendingPayload, setPendingPayload] = useState(null);
    const [wasActive, setWasActive] = useState(isActive);

    const submittedPendingRef = useRef(null);
    const isActiveRef = useRef(isActive);
    const actionRef = useRef(action);
    const onSuccessRef = useRef(onSuccess);

    if (isActive !== wasActive) {
        setWasActive(isActive);

        if (phase === 'waiting') {
            setPhase('idle');
            setPendingPayload(null);
        }
    }

    if (isActive && isConnected && phase === 'waiting' && pendingPayload !== null) {
        setPhase('in_flight');
    }

    useEffect(() => {
        isActiveRef.current = isActive;

        if (!isActive && phase !== 'in_flight') {
            submittedPendingRef.current = null;
        }
    }, [isActive, phase]);

    useEffect(() => {
        actionRef.current = action;
    }, [action]);

    useEffect(() => {
        onSuccessRef.current = onSuccess;
    }, [onSuccess]);

    useEffect(() => {
        if (!isActive || phase !== 'in_flight' || pendingPayload === null) {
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
                if (submittedPendingRef.current !== payload || !isActiveRef.current) {
                    return;
                }

                if (succeeded) {
                    onSuccessRef.current?.();
                }
            })
            .finally(() => {
                if (submittedPendingRef.current === payload) {
                    submittedPendingRef.current = null;
                    setPendingPayload(null);
                    setPhase('idle');
                }
            });
    }, [isActive, phase, pendingPayload]);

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

            if (succeeded && isActiveRef.current) {
                onSuccessRef.current?.();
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
