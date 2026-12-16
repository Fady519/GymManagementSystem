/**
 * Short sounds for the check-in desk, made with the Web Audio API (no audio files to download).
 * "ok" = two rising tones, "error" = a low double buzz. Staff can hear the result without
 * looking at the screen.
 */
let audio: AudioContext | null = null;

export function playCue(kind: "ok" | "error") {
  try {
    audio ??= new AudioContext();
    const tones: [frequency: number, startsAt: number][] =
      kind === "ok"
        ? [
            [880, 0],
            [1320, 0.11],
          ]
        : [
            [196, 0],
            [196, 0.2],
          ];
    const now = audio.currentTime;
    for (const [frequency, startsAt] of tones) {
      const oscillator = audio.createOscillator();
      const gain = audio.createGain();
      oscillator.type = kind === "ok" ? "sine" : "square";
      oscillator.frequency.value = frequency;
      // Fade in and out quickly, otherwise the speaker "clicks".
      gain.gain.setValueAtTime(0.0001, now + startsAt);
      gain.gain.exponentialRampToValueAtTime(kind === "ok" ? 0.25 : 0.12, now + startsAt + 0.02);
      gain.gain.exponentialRampToValueAtTime(0.0001, now + startsAt + 0.16);
      oscillator.connect(gain).connect(audio.destination);
      oscillator.start(now + startsAt);
      oscillator.stop(now + startsAt + 0.18);
    }
  } catch {
    // No sound support: the screen still shows the result.
  }
}

/**
 * A soft two-note chime for a new staff notification (quieter and rounder than the desk cues).
 * Browsers only allow sound after the user has interacted with the page; until then it is silent.
 */
export function playChime() {
  try {
    audio ??= new AudioContext();
    if (audio.state === "suspended") void audio.resume();
    const now = audio.currentTime;
    for (const [frequency, startsAt] of [
      [660, 0],
      [990, 0.12],
    ] as const) {
      const oscillator = audio.createOscillator();
      const gain = audio.createGain();
      oscillator.type = "sine";
      oscillator.frequency.value = frequency;
      gain.gain.setValueAtTime(0.0001, now + startsAt);
      gain.gain.exponentialRampToValueAtTime(0.12, now + startsAt + 0.02);
      gain.gain.exponentialRampToValueAtTime(0.0001, now + startsAt + 0.3);
      oscillator.connect(gain).connect(audio.destination);
      oscillator.start(now + startsAt);
      oscillator.stop(now + startsAt + 0.32);
    }
  } catch {
    // No sound support: the toast and the badge still show it.
  }
}
