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
            // A previous attempt may have loaded the scene but failed to activate it.
            if (SceneManager.GetSceneByName(River).isLoaded)
            {
                Activate(ready, failed);
                return;
            }
            AsyncOperation operation;
            try
            {
#if UNITY_EDITOR
                // Editor Play can run with the reference scene list still active.
                operation = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                    "Assets/Scenes/" + River + ".unity", new LoadSceneParameters(LoadSceneMode.Additive));
#else
                if (!Application.CanStreamedLevelBeLoaded(River))
                {
                    failed("Include SakuraRiver in the Meta Quest build profile.");
                    return;
                }
                operation = SceneManager.LoadSceneAsync(River, LoadSceneMode.Additive);
#endif
            }
            catch (Exception error)
            {
                failed(error.Message);
                return;
            }
            if (operation == null)
            {
                failed("Could not load SakuraRiver.");
                return;
            }
            operation.completed += _ => Activate(ready, failed);
        }

        static void Activate(Action ready, Action<string> failed)
        {
            bool active;
            try
            {
                var scene = SceneManager.GetSceneByName(River);
                active = scene.isLoaded && SceneManager.SetActiveScene(scene);
            }
            catch (Exception error)
            {
                failed(error.Message);
                return;
            }
            if (active) ready();
            else failed("Could not activate SakuraRiver.");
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
