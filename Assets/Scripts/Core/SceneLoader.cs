using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TaikoRush
{
    public interface ISceneLoader
    {
        void Load(Action ready, Action<string> failed);
    }

    public sealed class SceneLoader : ISceneLoader
    {
        public const string River = "SakuraRiver";

        public void Load(Action ready, Action<string> failed)
        {
#if UNITY_EDITOR
            // Editor Play can run with the reference scene list still active.
            var operation = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/" + River + ".unity", new LoadSceneParameters(LoadSceneMode.Additive));
#else
            if (!Application.CanStreamedLevelBeLoaded(River))
            {
                failed("Include SakuraRiver in the Meta Quest build profile.");
                return;
            }

            var operation = SceneManager.LoadSceneAsync(River, LoadSceneMode.Additive);
#endif
            if (operation == null)
            {
                failed("Could not load SakuraRiver.");
                return;
            }
            operation.completed += _ =>
            {
                var scene = SceneManager.GetSceneByName(River);
                if (scene.isLoaded && SceneManager.SetActiveScene(scene)) ready();
                else failed("Could not activate SakuraRiver.");
            };
        }
    }

    public interface IPracticeSessionRegistry
    {
        IPracticeSession Current { get; }
        event Action Changed;
        void Register(IPracticeSession session);
        void Release(IPracticeSession session);
    }

    public sealed class PracticeSessionRegistry : IPracticeSessionRegistry
    {
        public IPracticeSession Current { get; private set; }
        public event Action Changed;

        public void Register(IPracticeSession session)
        {
            if (Current != null) throw new InvalidOperationException("Duplicate Sakura River session");
            Current = session ?? throw new ArgumentNullException(nameof(session));
            Changed?.Invoke();
        }

        public void Release(IPracticeSession session)
        {
            if (!ReferenceEquals(session, Current)) return;
            Current = null;
            Changed?.Invoke();
        }
    }
}
