using UnityEngine;

namespace MythMerge
{
    public partial class GameApp
    {
        private AudioClip christmasClick;
        private AudioClip christmasLift;
        private AudioClip christmasLand;
        private AudioClip christmasComplete;
        private AudioClip christmasMusic;

        private void PrepareChristmasAudio()
        {
            christmasClick = ChristmasTone("click", .045f, 620f, 460f);
            christmasLift = ChristmasTone("lift", .12f, 660f, 920f);
            christmasLand = ChristmasTone("landing", .11f, 930f, 1150f);
            christmasComplete = ChristmasMelody();
            christmasMusic = ChristmasAmbient();
            christmasLobby.MusicSource.clip = christmasMusic;
            christmasGame.MusicSource.clip = christmasMusic;
            christmasLobby.MusicSource.loop = true;
            christmasGame.MusicSource.loop = true;
        }

        private void RefreshChristmasMusic()
        {
            if (christmasLobby == null || christmasGame == null || christmasMusic == null)
            {
                return;
            }

            var active = christmasLobby.gameObject.activeInHierarchy ? christmasLobby.MusicSource : christmasGame.MusicSource;
            if (PlayerPrefs.GetInt(ChristmasPrefs + "Music", 1) == 0 || christmasSuspended)
            {
                active.Pause();
                return;
            }

            active.volume = .45f * .23f;
            if (!active.isPlaying)
            {
                active.Play();
            }
        }

        private void EnableChristmasMusic(bool enabled)
        {
            PlayerPrefs.SetInt(ChristmasPrefs + "Music", enabled ? 1 : 0);
            RefreshChristmasMusic();
        }

        private void EnableChristmasSound(bool enabled)
        {
            PlayerPrefs.SetInt(ChristmasPrefs + "Sound", enabled ? 1 : 0);
            PlayChristmasClick();
        }

        private void PlayChristmasClick()
        {
            PlayChristmasAudio(christmasClick);
        }

        private void PlayChristmasLift()
        {
            PlayChristmasAudio(christmasLift);
        }

        private void PlayChristmasLand()
        {
            PlayChristmasAudio(christmasLand);
        }

        private void PlayChristmasComplete()
        {
            PlayChristmasAudio(christmasComplete);
        }

        private void PlayChristmasAudio(AudioClip clip)
        {
            if (christmasSuspended || clip == null || PlayerPrefs.GetInt(ChristmasPrefs + "Sound", 1) == 0)
            {
                return;
            }

            var active = christmasLobby.gameObject.activeInHierarchy ? christmasLobby.EffectSource : christmasGame.EffectSource;
            if (active.isActiveAndEnabled)
            {
                active.PlayOneShot(clip, .7f * .46f);
            }
        }

        private void ReleaseChristmasAudio()
        {
            if (christmasLobby != null && christmasLobby.MusicSource != null)
            {
                christmasLobby.MusicSource.Stop();
                christmasLobby.MusicSource.clip = null;
            }

            if (christmasGame != null && christmasGame.MusicSource != null)
            {
                christmasGame.MusicSource.Stop();
                christmasGame.MusicSource.clip = null;
            }

            UnityEngine.Object.Destroy(christmasClick);
            UnityEngine.Object.Destroy(christmasLift);
            UnityEngine.Object.Destroy(christmasLand);
            UnityEngine.Object.Destroy(christmasComplete);
            UnityEngine.Object.Destroy(christmasMusic);
            christmasClick = christmasLift = christmasLand = christmasComplete = christmasMusic = null;
        }


        private static AudioClip ChristmasTone(string name, float length, float start, float end)
        {
            int count = Mathf.RoundToInt(44100 * length); var samples = new float[count]; float phase = 0;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count; phase += Mathf.Lerp(start, end, t) / 44100f;
                float envelope = Mathf.Min(t * length / .005f, (1 - t) * length / .015f, 1) * Mathf.Exp(-2 * t);
                samples[i] = (Mathf.Sin(phase * Mathf.PI * 2) + .15f * Mathf.Sin(phase * Mathf.PI * 4)) * envelope * .45f;
            }
            var c = AudioClip.Create(name, count, 1, 44100, false); c.SetData(samples, 0); return c;
        }
        private static AudioClip ChristmasMelody()
        {
            var samples = new float[26460]; float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            for (int i = 0; i < samples.Length; i++) for (int j = 0; j < 4; j++)
            {
                float t = i / 44100f - j * .11f;
                if (t >= 0 && t < .25f) samples[i] += Mathf.Sin(t * notes[j] * Mathf.PI * 2) * Mathf.Min(t / .005f, 1) * Mathf.Exp(-t * 14) * .23f;
            }
            var c = AudioClip.Create("pet celebration", samples.Length, 1, 44100, false); c.SetData(samples, 0); return c;
        }
        private static AudioClip ChristmasAmbient()
        {
            int n = 44100 * 12; var data = new float[n]; float[] notes = { 261.63f, 329.63f, 392, 493.88f, 392, 329.63f, 293.66f, 349.23f, 440, 523.25f, 440, 349.23f, 261.63f, 329.63f, 392, 523.25f };
            for (int i = 0; i < n; i++)
            {
                float t = i / 44100f, beat = t / .75f; int note = (int)beat % notes.Length; float local = (beat - Mathf.Floor(beat)) * .75f;
                float env = Mathf.Min(local / .015f, 1) * Mathf.Exp(-local * 5.5f);
                data[i] = (Mathf.Sin(local * notes[note] * Mathf.PI * 2) + .18f * Mathf.Sin(local * notes[note] * Mathf.PI * 4)) * env * .21f;
                data[i] *= Mathf.Min(t / .04f, (12 - t) / .04f, 1);
            }
            var c = AudioClip.Create("garden music", n, 1, 44100, false); c.SetData(data, 0); return c;
        }
    }
}
