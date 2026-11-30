using SundownCounty.CameraSystem;
using SundownCounty.Core;
using SundownCounty.Player;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Playables;

namespace SundownCounty.Cinematics
{
    /// <summary>
    /// Runs a scripted cutscene: Timeline (audio + Cinemachine camera track) is the clock; actors, shot cameras and
    /// props are sampled from it every frame so everything stays locked to the recording. Gameplay input is disabled,
    /// the real player is hidden, and control returns smoothly when the timeline ends.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class CutsceneDirector : MonoBehaviour
    {
        public string cutsceneId = "doncul_intro";
        public GameObject setRoot;              // actors, shot cameras, props (inactive outside the cutscene)
        public PlayableDirector director;
        public CutsceneActor[] actors;
        public CutsceneShotCamera[] shots;
        public CutsceneProps props;
        public float endTime = 27.4f;
        public Transform playerReturnPoint;
        public CinemachineBrain brain;
        public ThirdPersonCamera gameplayCamera;

        public bool IsPlaying { get; private set; }
        public float CurrentTime { get; private set; }
        public int CurrentShot { get; private set; } = -1;

        float startClock;
        GameObject player;

        public static CutsceneDirector Find(string id)
        {
            foreach (var d in FindObjectsByType<CutsceneDirector>(FindObjectsInactive.Include))
                if (d.cutsceneId == id) return d;
            return null;
        }

        void Awake()
        {
            if (setRoot) setRoot.SetActive(false);
            if (brain) brain.enabled = false;
        }

        public void Play()
        {
            if (IsPlaying) return;
            IsPlaying = true;
            PlayerInputReader.InputEnabled = false;
            player = GameObject.FindWithTag("Player");
            SetPlayerActive(false);
            if (setRoot) setRoot.SetActive(true);
            if (props) props.ResetProps();
            if (gameplayCamera) gameplayCamera.enabled = false;
            if (brain) brain.enabled = true;
            startClock = Time.time;
            SampleAll(0f, true);
            if (director) { director.time = 0; director.Play(); }
            GameEvents.RaiseCutsceneStarted(cutsceneId);
        }

        void Update()
        {
            if (!IsPlaying) return;
            float t = director && director.state == PlayState.Playing ? (float)director.time : Time.time - startClock;
            // If the director stopped on its own at the end of the timeline, fall back to the wall clock.
            if (director && director.state != PlayState.Playing && Time.time - startClock > 0.5f) t = Mathf.Max(t, Time.time - startClock);
            SampleAll(t, true);
            if (t >= endTime) Finish();
        }

        /// <summary>Pose everything for time t. Also used by editor tools to preview/capture shots.</summary>
        public void SampleAll(float t, bool physics)
        {
            CurrentTime = t;
            if (actors != null) foreach (var a in actors) if (a) a.Sample(t);
            if (props) props.Sample(t, physics && Application.isPlaying);
            CurrentShot = -1;
            if (shots != null)
                for (int i = 0; i < shots.Length; i++)
                {
                    var s = shots[i];
                    if (!s) continue;
                    s.Sample(t);
                    bool active = s.Contains(t) || (i == shots.Length - 1 && t >= s.end);
                    if (active) CurrentShot = i;
                    // Fallback priority (the Timeline Cinemachine track normally overrides this).
                    var cam = s.GetComponent<CinemachineCamera>();
                    if (cam) cam.Priority = active ? 50 : 0;
                }
        }

        public void Finish()
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            if (director) director.Stop();
            if (props) { props.Sample(0f, false); props.ResetProps(); } // door closes behind you
            if (setRoot) setRoot.SetActive(false);
            if (brain) brain.enabled = false;
            if (player)
            {
                var motor = player.GetComponent<PlayerMotor>();
                if (motor && playerReturnPoint) motor.Teleport(playerReturnPoint.position, playerReturnPoint.rotation);
                SetPlayerActive(true);
            }
            if (gameplayCamera)
            {
                gameplayCamera.enabled = true;
                if (player) gameplayCamera.SnapBehind(player.transform);
            }
            PlayerInputReader.InputEnabled = true;
            GameEvents.RaiseCutsceneFinished(cutsceneId);
        }

        void SetPlayerActive(bool on)
        {
            if (!player) return;
            foreach (var r in player.GetComponentsInChildren<Renderer>()) r.enabled = on;
            var motor = player.GetComponent<PlayerMotor>(); if (motor) motor.enabled = on;
            var cc = player.GetComponent<CharacterController>(); if (cc) cc.enabled = on;
            var inter = player.GetComponent<PlayerInteractor>(); if (inter) inter.Suppressed = !on;
        }
    }
}
