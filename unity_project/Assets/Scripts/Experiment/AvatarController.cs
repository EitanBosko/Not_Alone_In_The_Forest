using UnityEngine;

namespace NotAlone
{
    /// <summary>
    /// Greets the participant face to face, then follows behind along the walking direction.
    /// It changes place only through StandInFront and StartFollowing, which are called in the dark.
    /// </summary>
    public class AvatarController : MonoBehaviour
    {
        const float MinDistance = 1.5f, MaxDistance = 2f, SmoothTime = 0.35f;

        [SerializeField, Tooltip("At mouth height. The voice comes from here.")]
        AudioSource source;
        AudioClip placeholder;
        Transform head;
        float direction, distance, along, alongVelocity, side, sideVelocity;
        bool following;

        public bool IsSpeaking => source.isPlaying;

        public void Hide()
        {
            StopSpeaking();
            following = false;
            gameObject.SetActive(false);
        }

        public void StandInFront(Transform participant, float metres)
        {
            following = false;
            gameObject.SetActive(true);
            transform.SetPositionAndRotation(new Vector3(participant.position.x, 0f, participant.position.z + metres),
                Quaternion.Euler(0f, 180f, 0f));
        }

        /// <param name="forward">True when the participant walks towards +Z.</param>
        public void StartFollowing(Transform participant, bool forward, float metres)
        {
            gameObject.SetActive(true);
            head = participant;
            direction = forward ? 1f : -1f;
            distance = metres;
            along = head.position.z * direction - distance;
            side = head.position.x;
            alongVelocity = sideVelocity = 0f;
            following = true;
            Place();
        }

        void LateUpdate()
        {
            if (!following) return;
            float headAlong = head.position.z * direction;
            along = Mathf.SmoothDamp(along, headAlong - distance, ref alongVelocity, SmoothTime);
            along = Mathf.Clamp(along, headAlong - MaxDistance, headAlong - MinDistance);
            side = Mathf.SmoothDamp(side, head.position.x, ref sideVelocity, SmoothTime);
            Place();
        }

        void Place() => transform.SetPositionAndRotation(new Vector3(side, 0f, along * direction),
            Quaternion.LookRotation(new Vector3(0f, 0f, direction)));

        /// <summary>Plays the clip, or a neutral tone of a fixed length while the recording is missing.</summary>
        /// <returns>The length in seconds.</returns>
        public float Speak(AudioClip clip, float placeholderLength)
        {
            if (clip == null)
            {
                if (placeholder == null || !Mathf.Approximately(placeholder.length, placeholderLength))
                    placeholder = CreateTone(placeholderLength);
                clip = placeholder;
            }
            source.clip = clip;
            source.Play();
            return clip.length;
        }

        public void StopSpeaking() => source.Stop();

        static AudioClip CreateTone(float seconds)
        {
            const int rate = 44100;
            var data = new float[Mathf.RoundToInt(rate * seconds)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float edge = Mathf.Clamp01(Mathf.Min(t, seconds - t) / 0.05f);
                data[i] = 0.12f * edge * Mathf.Sin(2f * Mathf.PI * 220f * t) * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 3f * t));
            }
            var clip = AudioClip.Create("Placeholder tone", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
