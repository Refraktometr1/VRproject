using UnityEngine;
using Zenject;

namespace TaikoRush
{
    public sealed class Bootstrapper : MonoBehaviour
    {
        [Inject] GlobalStateMachine machine;

        void Start() => machine.StartGame();
    }
}
