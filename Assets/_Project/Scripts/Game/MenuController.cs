using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CarMatch.Game {
    public sealed class MenuController : MonoBehaviour {
        [SerializeField] private Button _playButton = null;

        public void Play() {
            _playButton.interactable = false;
            SceneManager.LoadScene("Game");
        }
    }
}
