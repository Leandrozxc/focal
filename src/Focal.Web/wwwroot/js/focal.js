// FOCAL minimal browser interop: theme, fullscreen, and optional notifications.
window.focal = (function () {
    const THEME_KEY = "focal-theme";

    function resolveTheme(mode) {
        if (mode === "light" || mode === "dark") {
            return mode;
        }
        return window.matchMedia && window.matchMedia("(prefers-color-scheme: light)").matches
            ? "light"
            : "dark";
    }

    function applyTheme(mode) {
        const normalized = mode || localStorage.getItem(THEME_KEY) || "dark";
        localStorage.setItem(THEME_KEY, normalized);
        const effective = resolveTheme(normalized);
        document.documentElement.setAttribute("data-theme", effective);
        return normalized;
    }

    function getTheme() {
        return localStorage.getItem(THEME_KEY) || "dark";
    }

    async function toggleFullscreen() {
        if (!document.fullscreenElement) {
            if (document.documentElement.requestFullscreen) {
                await document.documentElement.requestFullscreen();
                return true;
            }
            return false;
        } else {
            if (document.exitFullscreen) {
                await document.exitFullscreen();
            }
            return false;
        }
    }

    function isFullscreen() {
        return Boolean(document.fullscreenElement);
    }

    async function requestNotificationPermission() {
        if (!("Notification" in window)) {
            return "unsupported";
        }
        if (Notification.permission === "granted") {
            return "granted";
        }
        return await Notification.requestPermission();
    }

    function getNotificationPermission() {
        if (!("Notification" in window)) {
            return "unsupported";
        }
        return Notification.permission;
    }

    function showNotification(title, body) {
        if ("Notification" in window && Notification.permission === "granted") {
            new Notification(title, { body: body });
        }
    }

    function playCompletionChime() {
        try {
            const AudioCtx = window.AudioContext || window.webkitAudioContext;
            if (!AudioCtx) return;
            const ctx = new AudioCtx();
            const now = ctx.currentTime;

            const notes = [523.25, 659.25]; // Calm C5 -> E5 soft interval
            notes.forEach((freq, idx) => {
                const osc = ctx.createOscillator();
                const gain = ctx.createGain();
                osc.type = "sine";
                osc.frequency.setValueAtTime(freq, now + idx * 0.18);
                gain.gain.setValueAtTime(0.001, now + idx * 0.18);
                gain.gain.exponentialRampToValueAtTime(0.08, now + idx * 0.18 + 0.04);
                gain.gain.exponentialRampToValueAtTime(0.0001, now + idx * 0.18 + 0.65);
                osc.connect(gain);
                gain.connect(ctx.destination);
                osc.start(now + idx * 0.18);
                osc.stop(now + idx * 0.18 + 0.7);
            });
        } catch (e) {
            // Audio playback may be blocked until user interaction; fail silently.
        }
    }

    return {
        applyTheme,
        getTheme,
        toggleFullscreen,
        isFullscreen,
        requestNotificationPermission,
        getNotificationPermission,
        showNotification,
        playCompletionChime
    };
})();
