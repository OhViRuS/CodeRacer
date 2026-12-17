import { useEffect } from 'react';

// Stops the page behind an overlay from scrolling while `isLocked` is true. The scrollbar's
// width is kept as padding, so the page does not jump sideways when the scrollbar disappears.
// The page's previous styles are put back when the lock ends.
function useBodyScrollLock(isLocked) {
    useEffect(() => {
        if (!isLocked) {
            return undefined;
        }

        const previousOverflow = document.body.style.overflow;
        const previousPaddingRight = document.body.style.paddingRight;
        const scrollbarWidth = window.innerWidth - document.documentElement.clientWidth;

        document.body.style.overflow = 'hidden';
        if (scrollbarWidth > 0) {
            document.body.style.paddingRight = `${scrollbarWidth}px`;
        }

        return () => {
            document.body.style.overflow = previousOverflow;
            document.body.style.paddingRight = previousPaddingRight;
        };
    }, [isLocked]);
}

export default useBodyScrollLock;
