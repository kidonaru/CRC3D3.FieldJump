using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace CRC3D3.FieldJump
{
    internal sealed class RideSound
    {
        private static readonly AudioClip motorClip = Load("Motor");
        private static readonly AudioClip tireClip = Load("Tire");
        private static readonly AudioClip scrapeClip = Load("Scrape");
        private static readonly AudioClip skidClip = Load("Skid");
        private static readonly AudioClip skidStartClip = Load("SkidStart");
        private static readonly AudioClip gripClip = Load("Grip");
        private static readonly AudioClip jumpClip = Load("Jump");
        private static readonly AudioClip airJumpClip = Load("AirJump");
        private static readonly AudioClip landingClip = Load("Landing");
        private static readonly AudioClip countdownClip = Load("Countdown");
        private static readonly AudioClip startClip = Load("RaceStart");
        private static readonly AudioClip checkpointClip = Load("Checkpoint");
        private static readonly AudioClip goalClip = Load("Goal");

        private readonly AudioSource motor, tire, jump, airJump, landing;
        private readonly AudioSource scrape, skid, skidStart, grip, race;
        private bool drifting;

        internal RideSound(GameObject scooter)
        {
            AudioSource Source(AudioClip clip, bool loop)
            {
                var source = scooter.AddComponent<AudioSource>();
                source.outputAudioMixerGroup = GameMain.SoundManager.sePlayer.mixer.mixerGroup;
                source.playOnAwake = false;
                source.clip = clip;
                source.loop = loop;
                source.volume = 0f;
                return source;
            }

            motor = Source(motorClip, true);
            tire = Source(tireClip, true);
            scrape = Source(scrapeClip, true);
            skid = Source(skidClip, true);
            skidStart = Source(skidStartClip, false);
            skidStart.volume = .36f;
            grip = Source(gripClip, false);
            grip.volume = .30f;
            jump = Source(jumpClip, false);
            jump.volume = .62f;
            airJump = Source(airJumpClip, false);
            airJump.volume = 1f;
            landing = Source(landingClip, false);
            race = Source(countdownClip, false);
            race.volume = .55f;
        }

        private static AudioClip Load(string name)
        {
            using var stream = typeof(RideSound).Assembly.GetManifestResourceStream(name + ".pcm");
            using var reader = new BinaryReader(stream);
            var samples = new float[stream.Length / sizeof(short)];
            for (int i = 0; i < samples.Length; i++)
                samples[i] = reader.ReadInt16() / 32768f;
            var clip = AudioClip.Create(name, samples.Length, 1, 24000, false);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            clip.SetData(samples, 0);
            return clip;
        }

        internal void Jump() => jump.Play();

        internal void AirJump() => airJump.Play();

        internal void Countdown() => PlayRace(countdownClip);
        internal void RaceStart() => PlayRace(startClip);
        internal void StartDash() => skidStart.Play();
        internal void Checkpoint() => PlayRace(checkpointClip);
        internal void Goal() => PlayRace(goalClip);

        private void PlayRace(AudioClip clip)
        {
            race.clip = clip;
            race.Play();
        }

        internal void Land(float impact)
        {
            landing.volume = .78f * InverseLerp(2f, 10f, impact);
            if (landing.volume > 0f)
                landing.Play();
        }

        internal void Update(Vector3 velocity, bool grounded, float motorSpeed, float steer, float topSpeed)
        {
            float drive = Sqrt(motorSpeed / topSpeed);
            float roll = grounded ? Sqrt(Clamp01(Abs(velocity.z) / topSpeed)) : 0f;
            Loop(motor, .05f * drive, .6f + 1.15f * drive);
            Loop(tire, .27f * roll, .72f + .6f * roll);
            UpdateCornering(roll * Abs(steer), Abs(velocity.x), grounded && Time.deltaTime > 0f);
        }

        private void UpdateCornering(float turn, float lateral, bool grounded)
        {
            if (!grounded)
            {
                drifting = false;
                if (skidStart.isPlaying)
                    skidStart.Stop();
                if (grip.isPlaying)
                    grip.Stop();
            }
            else if (!drifting && lateral >= RideMotion.DriftStartSpeed)
            {
                drifting = true;
                skidStart.Play();
            }
            else if (drifting && lateral <= 3f)
            {
                drifting = false;
                grip.Play();
            }

            float slide = drifting ? InverseLerp(3f, 20f, lateral) : 0f;
            Loop(scrape, Max(.23f * turn, .43f * Sqrt(slide)), .9f + .25f * slide);
            Loop(skid, .035f * slide * slide, .72f + .32f * slide);
        }

        private static void Loop(AudioSource source, float volume, float pitch)
        {
            source.volume = MoveTowards(source.volume, volume, 6f * Time.unscaledDeltaTime);
            if (volume > 0f)
                source.pitch = pitch;
            if (source.volume == 0f)
            {
                if (source.isPlaying)
                    source.Stop();
            }
            else if (!source.isPlaying && !AudioListener.pause)
                source.Play();
        }
    }
}
