document.addEventListener('DOMContentLoaded', () => {
    const modal = document.getElementById('leaveQueueModal');
    const copy = document.getElementById('leaveModalCopy');
    const idInput = document.getElementById('leaveBookingId');

    if (!modal || !copy || !idInput) return;

    document.querySelectorAll('[data-open-leave-modal]').forEach(btn => {
        btn.addEventListener('click', () => {
            const bookingId = btn.getAttribute('data-open-leave-modal') || '';
            const title = btn.getAttribute('data-event-title') || 'this event';
            const isPaid = btn.getAttribute('data-is-paid') === 'true';

            idInput.value = bookingId;
            copy.textContent = isPaid
                ? `Are you sure you want to leave the queue for "${title}"? Your full fee will be refunded automatically.`
                : `Are you sure you want to leave the queue for "${title}"? You will lose your current position.`;
            modal.hidden = false;
        });
    });

    document.querySelectorAll('[data-qr-value]').forEach(box => {
        const value = box.getAttribute('data-qr-value');
        const canvas = box.querySelector('canvas');
        if (!value || !canvas || typeof window.QRCode === 'undefined') return;

        // Adapt to the exact API of your local QR library (e.g., QRCode.toCanvas or new QRCode(...))
        if (typeof window.QRCode.toCanvas === 'function') {
            window.QRCode.toCanvas(canvas, value, {
                width: 160,
                margin: 1,
                color: { dark: '#0F1B4D', light: '#FFFFFF' }
            });
        }
    });
});
