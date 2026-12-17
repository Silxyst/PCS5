// language: JavaScript (Web Audio API), file: ps5-frontend/public/audio.js, target: Authentic PS5 UI Soundscape
class PS5AudioEngine {
  constructor() {
    this.ctx = null;
    this.enabled = true;
    this.ambientEnabled = true;
    this.ambientNodes = null;
    this.ambientVolume = 1.0;
    this.sfxVolume = 1.0;
  }

  ensureContext() {
    if (!this.enabled) return null;
    if (!this.ctx) {
      const AudioCtx = window.AudioContext || window.webkitAudioContext;
      if (!AudioCtx) return null;
      this.ctx = new AudioCtx();
    }
    if (this.ctx.state === 'suspended') {
      this.ctx.resume().catch(() => {});
    }
    return this.ctx;
  }

  setEnabled(val) {
    this.enabled = Boolean(val);
    if (!this.enabled) this.stopAmbient();
  }

  setVolumes(ambientPct = 100, sfxPct = 100) {
    this.ambientVolume = Math.max(0, Math.min(1, Number(ambientPct) / 100));
    this.sfxVolume = Math.max(0, Math.min(1, Number(sfxPct) / 100));
    if (this.ambientNodes && this.ctx) {
      const target = Math.max(0.0001, 0.024 * this.ambientVolume);
      this.ambientNodes.master.gain.setTargetAtTime(target, this.ctx.currentTime, 0.08);
    }
  }

  startAmbient() {
    if (!this.enabled || !this.ambientEnabled || this.ambientNodes) return;
    const ctx = this.ensureContext();
    if (!ctx) return;

    const master = ctx.createGain();
    master.gain.setValueAtTime(0.0001, ctx.currentTime);
    master.gain.linearRampToValueAtTime(Math.max(0.0001, 0.024 * this.ambientVolume), ctx.currentTime + 2.4);

    const filter = ctx.createBiquadFilter();
    filter.type = 'lowpass';
    filter.frequency.setValueAtTime(340, ctx.currentTime);

    // Subtle PS5 ethereal Cmaj9 shimmer pad
    const freqs = [130.81, 196.0, 246.94, 293.66];
    const oscs = freqs.map((f, i) => {
      const osc = ctx.createOscillator();
      osc.type = i % 2 === 0 ? 'sine' : 'triangle';
      osc.frequency.setValueAtTime(f, ctx.currentTime);
      osc.detune.setValueAtTime((i - 1.5) * 4, ctx.currentTime);
      osc.connect(filter);
      osc.start();
      return osc;
    });

    filter.connect(master);
    master.connect(ctx.destination);
    this.ambientNodes = { oscs, master, filter };
  }

  stopAmbient() {
    if (!this.ambientNodes || !this.ctx) return;
    const { oscs, master } = this.ambientNodes;
    const now = this.ctx.currentTime;
    try {
      master.gain.cancelScheduledValues(now);
      master.gain.setValueAtTime(master.gain.value, now);
      master.gain.exponentialRampToValueAtTime(0.0001, now + 0.5);
      setTimeout(() => {
        oscs.forEach((o) => { try { o.stop(); } catch {} });
      }, 550);
    } catch {}
    this.ambientNodes = null;
  }

  toggleAmbient() {
    this.ambientEnabled = !this.ambientEnabled;
    if (this.ambientEnabled) this.startAmbient();
    else this.stopAmbient();
    return this.ambientEnabled;
  }

  // Authentic PS5 soft crystalline focus tick (dual harmonic)
  playNav() {
    this.playMove();
  }

  playMove() {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;

    const osc1 = ctx.createOscillator();
    const osc2 = ctx.createOscillator();
    const gain = ctx.createGain();

    osc1.type = 'sine';
    osc2.type = 'triangle';
    osc1.frequency.setValueAtTime(640, now);
    osc1.frequency.exponentialRampToValueAtTime(920, now + 0.036);
    osc2.frequency.setValueAtTime(1280, now);
    osc2.frequency.exponentialRampToValueAtTime(1640, now + 0.036);

    gain.gain.setValueAtTime(0.0001, now);
    gain.gain.linearRampToValueAtTime(Math.max(0.0001, 0.042 * this.sfxVolume), now + 0.005);
    gain.gain.exponentialRampToValueAtTime(0.0001, now + 0.058);

    osc1.connect(gain);
    osc2.connect(gain);
    gain.connect(ctx.destination);
    osc1.start(now);
    osc2.start(now);
    osc1.stop(now + 0.065);
    osc2.stop(now + 0.065);
  }

  // PS5 warm glassy confirm chime
  playConfirm() {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    [523.25, 783.99, 1046.5].forEach((freq, idx) => {
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = 'sine';
      const t = now + idx * 0.032;
      osc.frequency.setValueAtTime(freq, t);
      gain.gain.setValueAtTime(0.0001, t);
      gain.gain.linearRampToValueAtTime(Math.max(0.0001, (idx === 2 ? 0.035 : 0.055) * this.sfxVolume), t + 0.01);
      gain.gain.exponentialRampToValueAtTime(0.0001, t + 0.24);
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start(t);
      osc.stop(t + 0.26);
    });
  }

  // PS5 soft muted back sweep
  playBack() {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    const osc = ctx.createOscillator();
    const gain = ctx.createGain();
    osc.type = 'sine';
    osc.frequency.setValueAtTime(440, now);
    osc.frequency.exponentialRampToValueAtTime(220, now + 0.1);
    gain.gain.setValueAtTime(0.0001, now);
    gain.gain.linearRampToValueAtTime(Math.max(0.0001, 0.048 * this.sfxVolume), now + 0.008);
    gain.gain.exponentialRampToValueAtTime(0.0001, now + 0.12);
    osc.connect(gain);
    gain.connect(ctx.destination);
    osc.start(now);
    osc.stop(now + 0.13);
  }

  // PS5 Control Center glide chord
  playControlCenter() {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    [392.0, 493.88, 587.33, 783.99].forEach((freq, idx) => {
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = 'sine';
      const t = now + idx * 0.025;
      osc.frequency.setValueAtTime(freq, t);
      gain.gain.setValueAtTime(0.0001, t);
      gain.gain.linearRampToValueAtTime(Math.max(0.0001, 0.036 * this.sfxVolume), t + 0.018);
      gain.gain.exponentialRampToValueAtTime(0.0001, t + 0.32);
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start(t);
      osc.stop(t + 0.34);
    });
  }

  // PS5 Notification chime
  playNotification() {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    [587.33, 880.0].forEach((freq, idx) => {
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = 'sine';
      const t = now + idx * 0.055;
      osc.frequency.setValueAtTime(freq, t);
      gain.gain.setValueAtTime(0.0001, t);
      gain.gain.linearRampToValueAtTime(Math.max(0.0001, 0.038 * this.sfxVolume), t + 0.012);
      gain.gain.exponentialRampToValueAtTime(0.0001, t + 0.28);
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start(t);
      osc.stop(t + 0.3);
    });
  }

  // Authentic PS5 Trophy Unlock Chime (bronze / silver / gold / platinum)
  playTrophyUnlock(tier = 'gold') {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    const notes = tier === 'platinum'
      ? [523.25, 659.25, 783.99, 1046.5, 1318.51, 1567.98]
      : tier === 'gold'
        ? [587.33, 739.99, 880.0, 1174.66]
        : [523.25, 659.25, 1046.5];

    notes.forEach((freq, idx) => {
      const osc = ctx.createOscillator();
      const harm = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = 'sine';
      harm.type = 'triangle';
      const t = now + idx * 0.085;
      osc.frequency.setValueAtTime(freq, t);
      harm.frequency.setValueAtTime(freq * 2, t);
      const peak = Math.max(0.0001, 0.055 * this.sfxVolume);
      gain.gain.setValueAtTime(0.0001, t);
      gain.gain.linearRampToValueAtTime(peak, t + 0.015);
      gain.gain.exponentialRampToValueAtTime(0.0001, t + 0.95);
      osc.connect(gain);
      harm.connect(gain);
      gain.connect(ctx.destination);
      osc.start(t);
      harm.start(t);
      osc.stop(t + 1.0);
      harm.stop(t + 1.0);
    });
  }

  // Authentic PS5 Console Power-On Beep + Ethereal Swell (plays automatically on launch)
  playConsolePowerOn() {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;

    // 1. Subtle console hardware power-on beep
    const beep = ctx.createOscillator();
    const beepGain = ctx.createGain();
    beep.type = 'sine';
    beep.frequency.setValueAtTime(1760, now);
    beepGain.gain.setValueAtTime(0.0001, now);
    beepGain.gain.linearRampToValueAtTime(Math.max(0.0001, 0.032 * this.sfxVolume), now + 0.012);
    beepGain.gain.exponentialRampToValueAtTime(0.0001, now + 0.14);
    beep.connect(beepGain);
    beepGain.connect(ctx.destination);
    beep.start(now);
    beep.stop(now + 0.16);

    // 2. Deep cinematic PS5 nebula bass swell + harmonic shimmer
    const filter = ctx.createBiquadFilter();
    filter.type = 'lowpass';
    filter.frequency.setValueAtTime(180, now + 0.15);
    filter.frequency.exponentialRampToValueAtTime(1400, now + 1.8);
    filter.frequency.exponentialRampToValueAtTime(420, now + 3.4);
    filter.connect(ctx.destination);

    const padFreqs = [65.41, 130.81, 196.0, 293.66, 392.0, 523.25];
    padFreqs.forEach((f, idx) => {
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = idx < 2 ? 'sine' : 'triangle';
      const t = now + 0.18 + idx * 0.12;
      osc.frequency.setValueAtTime(f, t);
      gain.gain.setValueAtTime(0.0001, t);
      gain.gain.linearRampToValueAtTime(Math.max(0.0001, (idx < 2 ? 0.038 : 0.022) * this.sfxVolume), t + 0.55);
      gain.gain.exponentialRampToValueAtTime(0.0001, t + 2.8);
      osc.connect(gain);
      gain.connect(filter);
      osc.start(t);
      osc.stop(t + 2.9);
    });
  }

  // PS5 Startup golden chime (when entering Home OS)
  playBoot() {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    const chord = [261.63, 392.0, 493.88, 587.33, 783.99, 1046.5];
    chord.forEach((freq, idx) => {
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = 'sine';
      const t = now + idx * 0.075;
      osc.frequency.setValueAtTime(freq, t);
      gain.gain.setValueAtTime(0.0001, t);
      gain.gain.linearRampToValueAtTime(Math.max(0.0001, 0.044 * this.sfxVolume), t + 0.22);
      gain.gain.exponentialRampToValueAtTime(0.0001, t + 2.1);
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start(t);
      osc.stop(t + 2.2);
    });
    setTimeout(() => this.startAmbient(), 1200);
  }
}

window.ps5Audio = new PS5AudioEngine();
