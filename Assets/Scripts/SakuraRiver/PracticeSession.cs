using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using Zenject;

namespace TaikoRush
{
    public sealed class PracticeSession : IInitializable, ITickable, IDisposable, IPracticeSession
    {
        readonly IPracticeSessionRegistry registry;
        readonly PracticeKit kit;
        readonly PracticeSettings settings;
        readonly IPracticeControls controls;
        readonly IStickPoseSource poses;
        readonly CalibrationService calibration;
        readonly RiverView view;
        readonly Func<Playtest, bool> saveFeedback;
        readonly List<XRInputSubsystem> inputs = new List<XRInputSubsystem>();
        DrumLayout baseline;
        Vector3 offset;
        float angle;
        double lastTime;
        float completedUntil;
        RideType selection;
        RiverRide ride;
        double songStart, songTime;
        Playtest survey;
        bool feedbackSaved;
        public RiverRide CurrentRide => ride;
        public event Action<Command> Requested;

        public PracticeSession(IPracticeSessionRegistry registry, PracticeKit kit, PracticeSettings settings,
            IPracticeControls controls, IStickPoseSource poses, CalibrationService calibration, RiverView view,
            [InjectOptional] Func<Playtest, bool> saveFeedback = null)
        {
            this.registry = registry;
            this.kit = kit;
            this.settings = settings;
            this.controls = controls;
            this.poses = poses;
            this.calibration = calibration;
            this.view = view;
            this.saveFeedback = saveFeedback ?? (response => response.Save());
            angle = settings.stickAngle;
        }

        public void Initialize()
        {
            view.Setup(settings);
            kit.Hit += OnHit;
            Application.focusChanged += OnFocus;
            SubsystemManager.GetSubsystems(inputs);
            foreach (var input in inputs) input.trackingOriginUpdated += OnOriginChanged;
            registry.Register(this);
            Debug.Log("[Taiko] Sakura River session ready");
        }

        public void SetMode(Mode mode)
        {
            if (ride != null)
            {
                view.StopRide();
                ride = null;
                survey = null;
                kit.Invalidate();
            }
            kit.Switch(mode);
            completedUntil = 0;
            if (mode == Mode.Calibration) calibration.Reset();
        }

        public void Tick()
        {
            if (kit.Mode == Mode.Waiting) return;
            double now = Time.unscaledTimeAsDouble;
            if (now - lastTime > .15) ForgetSamples();
            lastTime = now;

            Grip head = poses.Head, left = poses.Read(Hand.Left), right = poses.Read(Hand.Right);
            bool ready = head.Valid && (settings.singleDrum || left.Valid) && right.Valid;
            if (!head.Valid) left = right = default;

            if (kit.Mode == Mode.Finish)
            {
                FinishInput(ready);
            }
            else if (kit.Mode == Mode.Calibration)
            {
                if (controls.Reset) ResetPlacement();
                if (!kit.Placed)
                {
                    view.ShowPrompt(head, left, right, settings.singleDrum);
                    if (calibration.Capture(head, left, right, now, settings.radius, out baseline))
                    {
                        kit.SetLayout(baseline);
                        view.Place(baseline);
                    }
                }
                else if (ready)
                {
                    Adjust();
                    if (controls.Confirm) Requested?.Invoke(Command.Confirm);
                }
            }
            else if (controls.Back)
            {
                Requested?.Invoke(kit.Mode == Mode.Free ? Command.Recalibrate : Command.Cancel);
            }
            else if (kit.Mode == Mode.Free && ready && !settings.singleDrum)
            {
                if (controls.Check) Requested?.Invoke(Command.StartCheck);
                else if (controls.Reset) selection = (RideType)(((int)selection + 1) % 3);
                else if (controls.Confirm) StartRide();
            }

            view.Stick(Hand.Left, settings.singleDrum ? default : left, angle);
            view.Stick(Hand.Right, right, angle);
            if (kit.Mode == Mode.Finish) return;
            if (kit.Mode == Mode.Ride) songTime = AudioSettings.dspTime - songStart;
            if (kit.Step(now, left, right, angle, settings.stickLength))
            {
                Requested?.Invoke(Command.Cancel);
                completedUntil = Time.unscaledTime + 2;
            }
            if (kit.Mode == Mode.Ride)
            {
                ride.Tick(songTime, now);
                view.ShowRide(ride, ready);
                if (ride.Finished)
                {
                    kit.Switch(Mode.Finish);
                    view.ShowFinish(ride, "X   Feedback");
                }
            }
            else if (kit.Placed)
                view.ShowActivity(kit, ready, Time.unscaledTime < completedUntil, selection);
        }

        void StartRide()
        {
            ride = new RiverRide(selection);
            survey = null;
            feedbackSaved = false;
            kit.Switch(Mode.Ride);
            songStart = view.BeginRide(ride);
        }

        void FinishInput(bool ready)
        {
            if (!controls.Back && !controls.Check && !controls.Confirm && !controls.Reset) return;
            if (survey != null)
            {
                if (controls.Back) survey = null;
                else
                {
                    bool? answer = controls.Reset ? (bool?)null : controls.Check;
                    bool shouldSave = survey.Complete ? controls.Check : survey.Answer(answer);
                    if (shouldSave && saveFeedback(survey))
                    {
                        feedbackSaved = true;
                        survey = null;
                    }
                }
            }
            else if (controls.Back)
            {
                Requested?.Invoke(Command.Cancel);
                return;
            }
            else if (ready && controls.Confirm)
            {
                StartRide();
                return;
            }
            else if (controls.Check && !feedbackSaved) survey = new Playtest(ride);
            if (survey != null) view.ShowQuestion(survey);
            else view.ShowFinish(ride, feedbackSaved ? "Saved" : "X   Feedback");
        }

        void Adjust()
        {
            Vector2 a = controls.LeftAdjustment;
            Vector2 b = controls.RightAdjustment;
            if (a.sqrMagnitude + b.sqrMagnitude < .01f) return;
            float dt = Mathf.Min(.05f, Time.unscaledDeltaTime);
            float minOffset = calibration.MinimumSpacing(baseline.Radius) - baseline.Spacing;
            offset.x = Mathf.Clamp(offset.x + a.x * .11f * dt, Mathf.Max(-.085f, minOffset), .13f);
            offset.y = Mathf.Clamp(offset.y + a.y * .24f * dt, -.35f, .35f);
            offset.z = Mathf.Clamp(offset.z + b.y * .24f * dt, -.23f, .25f);
            float nextAngle = Mathf.Clamp(angle + b.x * 42 * dt, -65, 65);
            var layout = calibration.Adjust(baseline, offset);
            // Held input at a limit must preserve the in-flight stroke.
            if (!layout.Center.Equals(kit.Layout.Center) || layout.Spacing != kit.Layout.Spacing)
            {
                kit.SetLayout(layout);
                view.Place(layout);
            }
            else if (nextAngle != angle)
            {
                // Changing just the tip direction can cross a stationary drumhead.
                kit.Invalidate();
            }
            angle = nextAngle;
        }

        void OnHit(DrumHit hit)
        {
            // DSP time can advance in blocks between frames. Keep the original
            // crossing time for comparing hands, even when scoring against audio.
            if (kit.Mode == Mode.Ride) ride.Strike(hit.Drum, songTime - (lastTime - hit.Time), hit.Time);
            float strength = settings.strength.Evaluate(hit.Speed);
            view.Respond(hit, strength);
            controls.Pulse(hit.Hand, strength, settings.pulseSeconds);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            Debug.Log($"[Taiko] #{hit.Id} {kit.Mode} {hit.Hand} {hit.Drum} t={hit.Time:F4} v={hit.Speed:F2} m/s");
#endif
        }

        void ForgetSamples()
        {
            calibration.Reset();
            kit.Invalidate();
        }

        void ResetPlacement()
        {
            ForgetSamples();
            offset = Vector3.zero;
            angle = settings.stickAngle;
            kit.ClearLayout();
            view.HideKit();
        }

        void OnFocus(bool focused) => ForgetSamples();
        void OnOriginChanged(XRInputSubsystem subsystem) => ForgetSamples();

        public void Dispose()
        {
            kit.Hit -= OnHit;
            Application.focusChanged -= OnFocus;
            foreach (var input in inputs) input.trackingOriginUpdated -= OnOriginChanged;
            registry.Release(this);
        }
    }
}
