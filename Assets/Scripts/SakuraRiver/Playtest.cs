using System;
using System.IO;
using UnityEngine;

namespace TaikoRush
{
    // Only completed, opt-in responses are written. No identifiers or pose history.
    [Serializable]
    public sealed class Playtest
    {
        public string test, intendedRoute, routeTaken;
        public bool autoRouted;
        public int score, bestCombo, spirit, perfect, good, miss;
        public string followedRings, understoodChoice, enjoyedDrumming, wantedAnotherRun, comfortable;
        int step;

        static readonly string[] Questions = {
            "Which route did you want?", "Could you follow the rings?",
            "Was the route choice clear?", "Did you enjoy drumming?",
            "Would you play again?", "Was the ride comfortable?"
        };

        public string Question => Questions[step];
        public string Options => (step == 0 ? "X   Garden     A   Shrine     Y   Neither" :
            "X   Yes     A   No     Y   Unsure") + "\nSaved on device after last answer     /     B   Cancel";

        public Playtest(RiverRide ride)
        {
            test = ride.Type.ToString();
            routeTaken = ride.Course.ToString();
            autoRouted = ride.Defaulted;
            score = ride.Score;
            bestCombo = ride.BestCombo;
            spirit = ride.Spirit;
            perfect = ride.Perfects;
            good = ride.Goods;
            miss = ride.Misses;
            if (!ride.Fork) step = 1;
        }

        public bool Answer(bool? yes)
        {
            string answer = !yes.HasValue ? "Unsure" : yes.Value ? "Yes" : "No";
            switch (step++)
            {
                case 0: intendedRoute = !yes.HasValue ? "Neither" : yes.Value ? "Garden" : "Shrine"; break;
                case 1:
                    followedRings = answer;
                    if (test == nameof(RideType.StraightTest)) step++;
                    break;
                case 2: understoodChoice = answer; break;
                case 3: enjoyedDrumming = answer; break;
                case 4: wantedAnotherRun = answer; break;
                case 5: comfortable = answer; break;
            }
            return step == Questions.Length;
        }

        public bool Save()
        {
            try
            {
                string path = Path.Combine(Application.persistentDataPath, "river-playtests.jsonl");
                File.AppendAllText(path, JsonUtility.ToJson(this) + "\n");
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Taiko] Could not save feedback: " + ex.Message);
                return false;
            }
        }
    }
}
