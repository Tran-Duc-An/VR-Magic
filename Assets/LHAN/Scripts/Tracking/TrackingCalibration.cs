using UnityEngine;

namespace LHAN.Tracking
{
    [System.Serializable]
    public sealed class TrackingCalibration
    {
        public const string PlayerPrefsKey = "LHAN.Calib.v2"; // v1 could hold angles taken from the keyboard;
        public float Yaw0 { get; private set; }
        public float Pitch0 { get; private set; }
        public float Roll0 { get; private set; }
        public Vector2 Gaze0 { get; private set; }
        public float HandScale0 { get; private set; } = 0.85f;

        public TrackingCalibration() { }
        public static bool HasSaved => PlayerPrefs.HasKey(PlayerPrefsKey);

        /// <summary>
        /// The neutral pose to use now. It belongs to the camera: the keyboard's "no key" is already straight ahead, and
        /// subtracting a camera angle from it would turn the knight for ever.
        /// </summary>
        public void Use(TrackingCalibration saved, bool cameraHead, bool cameraEyes)
        {
            Yaw0 = cameraHead ? saved.Yaw0 : 0f;
            Pitch0 = cameraHead ? saved.Pitch0 : 0f;
            Roll0 = cameraHead ? saved.Roll0 : 0f;
            Gaze0 = cameraEyes ? saved.Gaze0 : Vector2.zero;
            HandScale0 = saved.HandScale0;
        }

        /// <summary>Stores the current pose as neutral. Only channels a camera provides count; false when there was none.</summary>
        public bool Capture(TrackingSnapshot snapshot, bool cameraHead = true, bool cameraEyes = true)
        {
            if (snapshot == null || !(cameraHead && snapshot.Head.Valid) && !(cameraEyes && snapshot.Eyes.Valid)) return false;
            if (cameraHead && snapshot.Head.Valid)
            {
                Yaw0 = snapshot.Head.YawDeg;
                Pitch0 = snapshot.Head.PitchDeg;
                Roll0 = snapshot.Head.RollDeg;
            }
            if (cameraEyes && snapshot.Eyes.Valid) Gaze0 = snapshot.Eyes.Gaze;
            var hand = snapshot.Right.Valid ? snapshot.Right : snapshot.Left;
            if (cameraHead && hand.Valid && snapshot.Head.FaceSize.x > 0)
            {
                var aspect = snapshot.FrameSize.y > 0 ? (float)snapshot.FrameSize.x / snapshot.FrameSize.y : 1f;
                var wrist = hand.Points[0];
                var middle = hand.Points[9];
                var dx = (wrist.x - middle.x) * aspect;
                var dy = wrist.y - middle.y;
                var handSize = Mathf.Sqrt(dx * dx + dy * dy);
                HandScale0 = handSize / snapshot.Head.FaceSize.x;
            }
            Save();
            return true;
        }

        public void Reset()
        {
            Yaw0 = Pitch0 = Roll0 = 0;
            Gaze0 = Vector2.zero;
            HandScale0 = 0.85f;
            Save();
        }

        public void Save()
        {
            var json = JsonUtility.ToJson(new CalibrationData
            {
                yaw0 = Yaw0, pitch0 = Pitch0, roll0 = Roll0,
                gazeX = Gaze0.x, gazeY = Gaze0.y, handScale0 = HandScale0
            });
            PlayerPrefs.SetString(PlayerPrefsKey, json);
            PlayerPrefs.Save();
        }

        public void Load()
        {
            if (!PlayerPrefs.HasKey(PlayerPrefsKey)) return;
            try
            {
                var values = JsonUtility.FromJson<CalibrationData>(PlayerPrefs.GetString(PlayerPrefsKey));
                if (values == null) return;
                Yaw0 = values.yaw0; Pitch0 = values.pitch0; Roll0 = values.roll0;
                Gaze0 = new Vector2(values.gazeX, values.gazeY);
                HandScale0 = values.handScale0 > 0 ? values.handScale0 : 0.85f;
            }
            catch { Reset(); }
        }

        [System.Serializable]
        private sealed class CalibrationData
        {
            public float yaw0, pitch0, roll0, gazeX, gazeY, handScale0;
        }
    }
}
