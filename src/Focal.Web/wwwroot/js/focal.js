// FOCAL minimal browser interop: theme, fullscreen, notifications, dialog, shortcuts, and completion audio.
window.focal = (function () {
    const THEME_KEY = "focal-theme";
    const AUDIO_DB_NAME = "focal-audio-db";
    const AUDIO_STORE = "tracks";

    function customTrackKey(userId) {
        return userId ? `custom-completion:${userId}` : "custom-completion";
    }

    function getBrowserTimeZone() {
        try {
            return Intl.DateTimeFormat().resolvedOptions().timeZone || "UTC";
        } catch {
            return "UTC";
        }
    }

    function unlockAudio() {
        try {
            const AudioCtx = window.AudioContext || window.webkitAudioContext;
            if (!AudioCtx) return;
            const ctx = new AudioCtx();
            if (ctx.state === "suspended") {
                ctx.resume().catch(() => { });
            }
            const osc = ctx.createOscillator();
            const gain = ctx.createGain();
            gain.gain.setValueAtTime(0.00001, ctx.currentTime);
            osc.connect(gain);
            gain.connect(ctx.destination);
            osc.start(ctx.currentTime);
            osc.stop(ctx.currentTime + 0.01);
            setTimeout(() => ctx.close().catch(() => { }), 100);
        } catch {
            // ignore
        }
    }

    let activeAudioCtx = null;
    let activeHtmlAudio = null;
    let activeObjectUrl = null;
    let ambientCtx = null;
    let ambientGain = null;
    let lastFocusedBeforeDialog = null;
    let shortcutHandler = null;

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

    // --- IndexedDB storage for user-selected custom audio file ---
    function openAudioDb() {
        return new Promise((resolve, reject) => {
            if (!window.indexedDB) {
                reject(new Error("IndexedDB not supported"));
                return;
            }
            const req = indexedDB.open(AUDIO_DB_NAME, 1);
            req.onupgradeneeded = () => {
                const db = req.result;
                if (!db.objectStoreNames.contains(AUDIO_STORE)) {
                    db.createObjectStore(AUDIO_STORE);
                }
            };
            req.onsuccess = () => resolve(req.result);
            req.onerror = () => reject(req.error);
        });
    }

    async function saveCustomAudioFromInput(inputEl, userId) {
        if (!inputEl || !inputEl.files || inputEl.files.length === 0) {
            return { ok: false, error: "No audio file selected." };
        }
        const file = inputEl.files[0];
        if (!file.type.startsWith("audio/")) {
            return { ok: false, error: "Please select an audio file (MP3, WAV, OGG, or M4A)." };
        }
        if (file.size > 15 * 1024 * 1024) {
            return { ok: false, error: "Audio file must be 15 MB or smaller." };
        }

        try {
            const db = await openAudioDb();
            const key = customTrackKey(userId);
            await new Promise((resolve, reject) => {
                const tx = db.transaction(AUDIO_STORE, "readwrite");
                tx.objectStore(AUDIO_STORE).put({ name: file.name, type: file.type, blob: file }, key);
                tx.oncomplete = () => resolve();
                tx.onerror = () => reject(tx.error);
            });
            return { ok: true, name: file.name };
        } catch (e) {
            return { ok: false, error: "Could not save audio file in browser storage." };
        }
    }

    async function getCustomAudioName(userId) {
        try {
            const db = await openAudioDb();
            const key = customTrackKey(userId);
            return await new Promise((resolve) => {
                const tx = db.transaction(AUDIO_STORE, "readonly");
                const req = tx.objectStore(AUDIO_STORE).get(key);
                req.onsuccess = () => resolve(req.result ? req.result.name : "");
                req.onerror = () => resolve("");
            });
        } catch {
            return "";
        }
    }

    async function clearCustomAudio(userId) {
        stopCompletionSound();
        try {
            const db = await openAudioDb();
            const key = customTrackKey(userId);
            await new Promise((resolve) => {
                const tx = db.transaction(AUDIO_STORE, "readwrite");
                tx.objectStore(AUDIO_STORE).delete(key);
                tx.oncomplete = () => resolve();
                tx.onerror = () => resolve();
            });
        } catch {
            // ignore
        }
    }

    // --- Audio Playback & Synthesized Melodies ---
    function stopCompletionSound() {
        try {
            if (activeHtmlAudio) {
                activeHtmlAudio.pause();
                activeHtmlAudio.currentTime = 0;
                activeHtmlAudio = null;
            }
            if (activeObjectUrl) {
                URL.revokeObjectURL(activeObjectUrl);
                activeObjectUrl = null;
            }
            if (activeAudioCtx) {
                activeAudioCtx.close().catch(() => { });
                activeAudioCtx = null;
            }
        } catch {
            // ignore
        }
    }

    function playSynthNotes(notes, waveType, masterGain) {
        const AudioCtx = window.AudioContext || window.webkitAudioContext;
        if (!AudioCtx) return false;

        const ctx = new AudioCtx();
        activeAudioCtx = ctx;
        const now = ctx.currentTime + 0.02;

        notes.forEach((n) => {
            const osc = ctx.createOscillator();
            const gain = ctx.createGain();
            osc.type = n.type || waveType || "sine";
            osc.frequency.setValueAtTime(n.freq, now + n.at);

            const peak = (n.vol !== undefined ? n.vol : 1) * (masterGain || 0.09);
            const attack = n.attack || 0.03;
            const dur = n.dur || 0.9;

            gain.gain.setValueAtTime(0.0001, now + n.at);
            gain.gain.exponentialRampToValueAtTime(peak, now + n.at + attack);
            gain.gain.exponentialRampToValueAtTime(0.0001, now + n.at + dur);

            osc.connect(gain);
            gain.connect(ctx.destination);
            osc.start(now + n.at);
            osc.stop(now + n.at + dur + 0.05);
        });
        return true;
    }

    async function playCompletionSound(preset, userId) {
        stopCompletionSound();
        const choice = preset || "WarmPiano";

        if (choice === "Custom") {
            try {
                const db = await openAudioDb();
                const key = customTrackKey(userId);
                const record = await new Promise((resolve) => {
                    const tx = db.transaction(AUDIO_STORE, "readonly");
                    const req = tx.objectStore(AUDIO_STORE).get(key);
                    req.onsuccess = () => resolve(req.result || null);
                    req.onerror = () => resolve(null);
                });

                if (record && record.blob) {
                    activeObjectUrl = URL.createObjectURL(record.blob);
                    activeHtmlAudio = new Audio(activeObjectUrl);
                    activeHtmlAudio.volume = 0.75;
                    await activeHtmlAudio.play();
                    return true;
                }
            } catch {
                // Fallback to WarmPiano if custom file is missing or blocked
            }
        }

        try {
            switch (choice) {
                case "GentleChime":
                    return playSynthNotes([
                        { freq: 523.25, at: 0.0, dur: 0.85 },
                        { freq: 659.25, at: 0.22, dur: 1.1 }
                    ], "sine", 0.09);

                case "LofiMelody":
                    return playSynthNotes([
                        { freq: 349.23, at: 0.00, dur: 0.85, type: "triangle" }, // F4
                        { freq: 440.00, at: 0.26, dur: 0.85, type: "triangle" }, // A4
                        { freq: 523.25, at: 0.52, dur: 0.95, type: "triangle" }, // C5
                        { freq: 659.25, at: 0.82, dur: 1.10, type: "sine" },     // E5
                        { freq: 587.33, at: 1.20, dur: 0.90, type: "triangle" }, // D5
                        { freq: 523.25, at: 1.52, dur: 1.60, type: "sine" }      // C5
                    ], "triangle", 0.08);

                case "ZenBowl":
                    return playSynthNotes([
                        { freq: 220.0, at: 0.0, dur: 3.2, attack: 0.12, vol: 1.0, type: "sine" },
                        { freq: 221.6, at: 0.0, dur: 3.2, attack: 0.12, vol: 0.7, type: "sine" },
                        { freq: 440.0, at: 0.05, dur: 2.4, attack: 0.10, vol: 0.35, type: "sine" },
                        { freq: 659.25, at: 0.1, dur: 1.8, attack: 0.08, vol: 0.18, type: "sine" }
                    ], "sine", 0.09);

                case "BrightBell":
                    return playSynthNotes([
                        { freq: 392.00, at: 0.00, dur: 0.75 }, // G4
                        { freq: 493.88, at: 0.16, dur: 0.80 }, // B4
                        { freq: 587.33, at: 0.32, dur: 0.90 }, // D5
                        { freq: 783.99, at: 0.50, dur: 1.45 }  // G5
                    ], "sine", 0.09);

                case "WarmPiano":
                default:
                    return playSynthNotes([
                        { freq: 261.63, at: 0.00, dur: 1.6, type: "triangle", vol: 0.8 }, // C4
                        { freq: 329.63, at: 0.18, dur: 1.5, type: "triangle", vol: 0.85 }, // E4
                        { freq: 392.00, at: 0.36, dur: 1.5, type: "sine", vol: 0.9 },     // G4
                        { freq: 493.88, at: 0.54, dur: 1.6, type: "sine", vol: 0.9 },     // B4
                        { freq: 587.33, at: 0.76, dur: 1.9, type: "sine", vol: 1.0 }      // D5
                    ], "triangle", 0.08);
            }
        } catch {
            return false;
        }
    }

    function playCompletionChime() {
        return playCompletionSound("GentleChime");
    }

    // --- Ambient Study Space Web Audio Synthesizer ---
    function stopAmbientSound() {
        try {
            if (ambientGain && ambientCtx) {
                ambientGain.gain.setTargetAtTime(0.0001, ambientCtx.currentTime, 0.08);
            }
            if (ambientCtx) {
                const ctxToClose = ambientCtx;
                ambientCtx = null;
                ambientGain = null;
                setTimeout(() => ctxToClose.close().catch(() => { }), 250);
            }
        } catch {
            // ignore
        }
    }

    function createNoiseBuffer(ctx, brown) {
        const bufferSize = ctx.sampleRate * 3;
        const buffer = ctx.createBuffer(1, bufferSize, ctx.sampleRate);
        const output = buffer.getChannelData(0);
        let lastOut = 0.0;
        for (let i = 0; i < bufferSize; i++) {
            const white = Math.random() * 2 - 1;
            if (brown) {
                output[i] = (lastOut + (0.02 * white)) / 1.02;
                lastOut = output[i];
                output[i] *= 3.2;
            } else {
                // Soft pink-ish approximation
                output[i] = (lastOut * 0.85) + (white * 0.15);
                lastOut = output[i];
                output[i] *= 1.8;
            }
        }
        return buffer;
    }

    function startAmbientSound(space, volume) {
        stopAmbientSound();
        if (!space || space === "None") return false;

        try {
            const AudioCtx = window.AudioContext || window.webkitAudioContext;
            if (!AudioCtx) return false;
            const ctx = new AudioCtx();
            if (ctx.state === "suspended") {
                ctx.resume().catch(() => { });
            }

            const vol = Math.max(0.01, Math.min(1.0, volume !== undefined ? volume : 0.35));
            const master = ctx.createGain();
            master.gain.setValueAtTime(0.0001, ctx.currentTime);

            const useBrown = (space === "CoffeeShop" || space === "QuietNight");
            const source = ctx.createBufferSource();
            source.buffer = createNoiseBuffer(ctx, useBrown);
            source.loop = true;

            const filter = ctx.createBiquadFilter();
            let targetGain = 0.06 * vol;

            switch (space) {
                case "RainyAfternoon":
                    filter.type = "lowpass";
                    filter.frequency.setValueAtTime(950, ctx.currentTime);
                    targetGain = 0.11 * vol;
                    break;
                case "CoffeeShop":
                    filter.type = "bandpass";
                    filter.frequency.setValueAtTime(420, ctx.currentTime);
                    filter.Q.setValueAtTime(0.7, ctx.currentTime);
                    targetGain = 0.12 * vol;
                    break;
                case "Forest":
                    filter.type = "bandpass";
                    filter.frequency.setValueAtTime(620, ctx.currentTime);
                    filter.Q.setValueAtTime(1.1, ctx.currentTime);
                    targetGain = 0.09 * vol;
                    const lfo = ctx.createOscillator();
                    const lfoGain = ctx.createGain();
                    lfo.frequency.setValueAtTime(0.14, ctx.currentTime);
                    lfoGain.gain.setValueAtTime(220, ctx.currentTime);
                    lfo.connect(lfoGain);
                    lfoGain.connect(filter.frequency);
                    lfo.start();
                    break;
                case "QuietNight":
                    filter.type = "lowpass";
                    filter.frequency.setValueAtTime(260, ctx.currentTime);
                    targetGain = 0.08 * vol;
                    break;
                case "Library":
                default:
                    filter.type = "lowpass";
                    filter.frequency.setValueAtTime(340, ctx.currentTime);
                    targetGain = 0.045 * vol;
                    break;
            }

            source.connect(filter);
            filter.connect(master);
            master.connect(ctx.destination);
            source.start();

            master.gain.setTargetAtTime(targetGain, ctx.currentTime, 0.35);

            ambientCtx = ctx;
            ambientGain = master;
            return true;
        } catch {
            return false;
        }
    }

    function openDialog(el) {
        if (!el || typeof el.showModal !== "function") return;
        if (!el.open) {
            lastFocusedBeforeDialog = document.activeElement;
            el.showModal();
        }
    }

    function closeDialog(el) {
        if (!el || typeof el.close !== "function") return;
        if (el.open) {
            el.close();
        }
        if (lastFocusedBeforeDialog && typeof lastFocusedBeforeDialog.focus === "function") {
            lastFocusedBeforeDialog.focus();
            lastFocusedBeforeDialog = null;
        }
    }

    function registerFocusShortcuts(dotNetRef) {
        unregisterFocusShortcuts();
        shortcutHandler = function (e) {
            if (e.metaKey || e.ctrlKey || e.altKey) return;
            const tag = (e.target && e.target.tagName) ? e.target.tagName.toLowerCase() : "";
            if (tag === "input" || tag === "textarea" || tag === "select" || tag === "button") return;
            if (document.querySelector("dialog[open]")) return;

            if (e.code === "Space") {
                e.preventDefault();
                dotNetRef.invokeMethodAsync("OnShortcutTogglePauseAsync");
            } else if (e.key === "f" || e.key === "F") {
                e.preventDefault();
                dotNetRef.invokeMethodAsync("OnShortcutToggleFullscreenAsync");
            }
        };
        window.addEventListener("keydown", shortcutHandler);
    }

    function unregisterFocusShortcuts() {
        if (shortcutHandler) {
            window.removeEventListener("keydown", shortcutHandler);
            shortcutHandler = null;
        }
    }

    return {
        applyTheme,
        getTheme,
        getBrowserTimeZone,
        unlockAudio,
        toggleFullscreen,
        isFullscreen,
        requestNotificationPermission,
        getNotificationPermission,
        showNotification,
        playCompletionChime,
        playCompletionSound,
        stopCompletionSound,
        startAmbientSound,
        stopAmbientSound,
        saveCustomAudioFromInput,
        getCustomAudioName,
        clearCustomAudio,
        openDialog,
        closeDialog,
        registerFocusShortcuts,
        unregisterFocusShortcuts
    };
})();
