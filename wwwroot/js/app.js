window.scrollToBottom = (id) => {
    const el = document.getElementById(id);
    if (el) el.scrollTop = el.scrollHeight;
};

window.focusElement = (id) => {
    const el = document.getElementById(id);
    if (el) { el.focus(); }
};

window.resetTextarea = (id) => {
    const el = document.getElementById(id);
    if (el) { el.value = ''; el.style.height = 'auto'; }
};

// Auto-resize textarea
document.addEventListener('input', (e) => {
    if (e.target.id === 'msgInput') {
        e.target.style.height = 'auto';
        e.target.style.height = Math.min(e.target.scrollHeight, 160) + 'px';
    }
});

// Notification sound (optional, silent if no audio context)
window.playNotification = () => {
    try {
        const ctx = new (window.AudioContext || window.webkitAudioContext)();
        const osc = ctx.createOscillator();
        const gain = ctx.createGain();
        osc.connect(gain);
        gain.connect(ctx.destination);
        osc.frequency.value = 880;
        gain.gain.setValueAtTime(0.1, ctx.currentTime);
        gain.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + 0.3);
        osc.start(ctx.currentTime);
        osc.stop(ctx.currentTime + 0.3);
    } catch { /* silently ignore */ }
};
