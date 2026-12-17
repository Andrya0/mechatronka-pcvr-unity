using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;

namespace Mechatronka
{
    public sealed class SceneDirector : MonoBehaviour
    {
        [SerializeField] bool menu = false;
        Foundry art;
        Coast coast;
        InputRig rig;
        FlightDeck interfaceDeck;
        Emitter emitter;
        DroneSquadron squadron;
        Effects effects;
        Soundscape sound;
        Impulse impulse;
        CapsuleOutput capsule;
        VestOutput vest;
        Mission mission;
        LineRenderer vrSight;
        float lastHit, sinceVapor, trainingConfirmDelay;
        bool paused, trainingCleared, lastCursor, open, blockFire;
        bool vestActive;
        ActionSink events;
        const string BestKey = "Mechatronka.best";

        sealed class ActionSink
        {
            public System.Action<DroneKind, int> Spawn;
            public System.Action<Drone> Breach;
        }

        void Awake()
        {
            Application.targetFrameRate = 90;
            QualitySettings.vSyncCount = 0;
            Application.backgroundLoadingPriority = ThreadPriority.BelowNormal;
            art = new Foundry();
            coast = new Coast(art);
            emitter = new Emitter(art, Coast.EmitterLocation);
            Vector3 overview = new(0, 5.4f, -13.8f);
            var look = Quaternion.LookRotation(new Vector3(0, 2.9f, 1.2f) - overview);
            rig = new InputRig(menu ? overview : Coast.OperatorLocation, menu ? look : Quaternion.identity, !menu);
            sound = new Soundscape(art, Coast.EmitterLocation);
            interfaceDeck = new FlightDeck(rig.Camera, menu, () => Load("Station"), MenuBack, Quit, sound);
            rig.Root.gameObject.AddComponent<XRInteractionManager>();
            if (menu) return;
            capsule = CapsuleOutput.OpenForGame();
            vest = VestOutput.ForGame();

            mission = new Mission();
            effects = new Effects(art);
            squadron = new DroneSquadron(art);
            squadron.Launch(DroneKind.Swift, 1, 0, true);
            impulse = new Impulse(art, emitter, squadron, effects, sound, OnImpact);
            events = new ActionSink { Spawn = (type, index) => squadron.Launch(type, mission.Wave, index), Breach = OnBreach };
            vrSight = Foundry.Node("Binocular impulse sight", emitter.Muzzle, new(0, 0, 25)).gameObject.AddComponent<LineRenderer>();
            vrSight.useWorldSpace = false;
            vrSight.loop = true;
            vrSight.positionCount = 24;
            vrSight.startWidth = vrSight.endWidth = .038f;
            vrSight.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            vrSight.sharedMaterial = art.Pulse;
            for (int i = 0; i < 24; i++)
            {
                float radians = 2 * Mathf.PI * i / 24;
                vrSight.SetPosition(i, new(Mathf.Cos(radians) * .32f, Mathf.Sin(radians) * .32f, 0));
            }
            vrSight.enabled = false;
            rig.CenterDesktop(0);
            rig.FrameDesktop(emitter);
        }

        void Update()
        {
            if (open) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            bool live = !menu && !paused && mission.Phase is Phase.Tutorial or Phase.Wave or Phase.Countdown;
            var command = rig.Read(live, !menu);
            interfaceDeck.Mode(rig.IsVr);
            if (menu)
            {
                coast.Animate(dt);
                emitter.Step(Mathf.Sin(Time.unscaledTime * .29f) * 6, 13, dt);
                if (interfaceDeck.ShowingSoundSettings)
                {
                    if (command.Pause || command.Recharge) interfaceDeck.ToggleSoundSettings();
                    else
                    {
                        if (command.VolumeStep != 0) interfaceDeck.ChangeVolume(command.VolumeStep);
                        if (command.Accept) sound.TestVolume();
                    }
                }
                else if (command.Recharge && !interfaceDeck.ShowingHelp) interfaceDeck.ToggleSoundSettings();
                else if (command.Recharge || command.Pause || (interfaceDeck.ShowingHelp && command.Accept)) interfaceDeck.ToggleHelp();
                else if (command.Accept) Load("Station");
                return;
            }

            bool trackingLost = rig.IsVr && (!rig.HeadTracked || !rig.RightAimTracked);
            if (trackingLost && live) paused = true;
            if (command.Pause && (mission.Phase is Phase.Tutorial or Phase.Wave or Phase.Countdown || paused))
            {
                paused = !paused;
                blockFire = true;
            }
            bool dialog = paused || mission.Phase is Phase.Report or Phase.Victory or Phase.Defeat;
            if (dialog && rig.IsVr && command.Recharge) Load("Menu");
            if (dialog && command.Accept) Advance();
            if (open) return;
            bool vestNow = Application.isFocused && !trackingLost && !paused &&
                mission.Phase is Phase.Tutorial or Phase.Wave or Phase.Countdown;
            if (vestActive && !vestNow) vest?.Stop();
            vestActive = vestNow;
            SetCursor(!paused && !rig.IsVr && mission.Phase is Phase.Tutorial or Phase.Wave or Phase.Countdown);

            bool fired = false;
            if (!paused)
            {
                coast.Animate(dt);
                lastHit = Mathf.Max(0, lastHit - dt);
                trainingConfirmDelay = Mathf.Max(0, trainingConfirmDelay - dt);
                if (!dialog)
                {
                    if (command.Scan && squadron.Active.Count > 0)
                    {
                        Drone nearest = squadron.Active[0];
                        foreach (Drone candidate in squadron.Active)
                            if (candidate.Threat > nearest.Threat) nearest = candidate;
                        var offset = nearest.Position - emitter.Muzzle.position;
                        rig.CenterDesktop(Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg);
                        command.Yaw = rig.Yaw;
                        command.Pitch = rig.Pitch;
                    }
                    if (mission.Phase == Phase.Tutorial && command.Accept && (!rig.IsVr || trainingCleared && trainingConfirmDelay == 0)) Advance();
                    emitter.Step(command.Yaw, command.Pitch, dt);
                    if (!command.Fire) blockFire = false;
                    if (command.Recharge && !dialog) impulse.Cells.Recharge();
                    if (command.Fire && !blockFire && mission.Phase is Phase.Wave or Phase.Tutorial && !TrainingPhaseComplete() && impulse.TryPulse())
                    {
                        fired = true;
                        mission.RecordShot();
                        rig.Haptics();
                        PlayVest(VestEffect.Shot);
                    }
                    squadron.Step(dt, events.Breach);
                    bool recharging = impulse.Cells.Charging > 0;
                    impulse.Step(dt);
                    if (recharging && impulse.Cells.Charging <= 0) PlayVest(VestEffect.Recharge);
                    mission.Tick(dt, events.Spawn);
                }
                effects.Step(dt);
                sinceVapor += dt;
                if (sinceVapor > .8f)
                {
                    sinceVapor = 0;
                    effects.Vapor(new Vector3(29, 5.5f, 13));
                }
            }
            capsule?.Step(emitter.Yaw, emitter.Pitch, fired, Application.isFocused && !paused &&
                (mission.Phase is Phase.Tutorial or Phase.Countdown or Phase.Wave), rig.HeadTracked && rig.RightAimTracked,
                Time.realtimeSinceStartupAsDouble, paused && Application.isFocused);
            rig.FrameDesktop(emitter);
            vrSight.enabled = rig.IsVr && !dialog;
            float yawError = Mathf.Abs(Mathf.DeltaAngle(emitter.Yaw, command.Yaw));
            bool aligned = yawError < 2 && Mathf.Abs(emitter.Pitch - command.Pitch) < 2;
            interfaceDeck.Status(mission, impulse.Cells, emitter, squadron.Active, trainingCleared, aligned, lastHit, paused, Advance, trackingLost);
        }

        bool TrainingPhaseComplete() => mission.Phase == Phase.Tutorial && trainingCleared;

        void PlayVest(VestEffect effect)
        {
            if (vestActive) vest?.Play(effect);
        }

        void Advance()
        {
            if (rig.IsVr && (!rig.HeadTracked || !rig.RightAimTracked)) return;
            if (paused)
            {
                paused = false;
                blockFire = true;
                return;
            }
            if (mission.Phase is Phase.Victory or Phase.Defeat)
            {
                Load("Station");
                return;
            }
            if (mission.Phase is not (Phase.Tutorial or Phase.Report)) return;
            squadron.Clear();
            impulse.Reset();
            mission.Begin();
            blockFire = true;
            sound.Confirm();
        }

        void OnImpact(Drone drone)
        {
            lastHit = .25f;
            mission.RecordHit();
            PlayVest(drone.Integrity > 0 ? VestEffect.Hit : VestEffect.DroneDown);
            if (drone.Integrity > 0) return;
            squadron.Remove(drone);
            if (mission.Phase == Phase.Tutorial)
            {
                trainingCleared = true;
                trainingConfirmDelay = .9f;
                sound.Confirm();
                return;
            }
            Finish(drone, true);
        }

        void OnBreach(Drone drone)
        {
            PlayVest(VestEffect.Breach);
            effects.Impact(drone.Position, true);
            squadron.Remove(drone);
            sound.Warn();
            Finish(drone, false);
        }

        void Finish(Drone drone, bool destroyed)
        {
            mission.Resolve(drone.Kind, destroyed);
            if (mission.Phase == Phase.Report) sound.Confirm();
            if (mission.Phase is not (Phase.Victory or Phase.Defeat)) return;
            squadron.Clear();
            if (mission.Score > PlayerPrefs.GetInt(BestKey))
            {
                PlayerPrefs.SetInt(BestKey, mission.Score);
                PlayerPrefs.Save();
            }
            if (mission.Phase == Phase.Victory) sound.Confirm();
        }

        void SetCursor(bool locked)
        {
            if (lastCursor == locked) return;
            lastCursor = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                capsule?.Neutral();
                vest?.Stop();
            }
            if (menu || rig == null || rig.IsVr || focused || open || mission == null) return;
            if (mission.Phase is Phase.Tutorial or Phase.Countdown or Phase.Wave) paused = true;
        }

        void MenuBack()
        {
            if (menu) interfaceDeck.ToggleHelp();
            else Load("Menu");
        }

        void OnApplicationPause(bool suspended)
        {
            if (!suspended) return;
            capsule?.Neutral();
            vest?.Stop();
        }

        void OnApplicationQuit()
        {
            if (menu && interfaceDeck != null && interfaceDeck.ShowingSoundSettings) sound.SaveVolume();
        }

        void OnEnable() => Application.onBeforeRender += RefreshVrPose;

        void RefreshVrPose() => rig?.RefreshHeadPose();

        void OnDisable()
        {
            Application.onBeforeRender -= RefreshVrPose;
            capsule?.Neutral();
            vest?.Stop();
        }

        void OnDestroy()
        {
            capsule?.Dispose();
            art?.Release();
            SetCursor(false);
        }

        void Load(string scene)
        {
            if (open) return;
            open = true;
            SetCursor(false);
            SceneManager.LoadScene(scene);
        }

        static void Quit()
        {
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            #else
            Application.Quit();
            #endif
        }
    }
}
