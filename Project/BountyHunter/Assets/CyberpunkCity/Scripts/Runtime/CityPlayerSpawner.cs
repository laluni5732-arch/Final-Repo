using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Puts the player into the city when play starts: at the generator's custom spawn point if one is set,
    /// otherwise at the spawn point inside the generated hideout (or on a downtown sidewalk as a last resort).
    /// </summary>
    public static class CityPlayerSpawner
    {
        static GameObject _player;

        /// <summary>The spawned player object (null before play starts).</summary>
        public static GameObject Player => _player;

        /// <summary>
        /// Raised right after a new player object is created (before its Start runs). The main menu's save system
        /// uses it to restore a saved game; settings and the pause menu hook in here too.
        /// </summary>
        public static event System.Action<GameObject> PlayerSpawned;

        public static void SpawnOrMove(CyberpunkCityGenerator gen)
        {
            Vector3 pos;
            Quaternion rot;
            if (gen.customSpawnPoint != null) { pos = gen.customSpawnPoint.position; rot = gen.customSpawnPoint.rotation; }
            else if (gen.SpawnPoint != null) { pos = gen.SpawnPoint.transform.position; rot = gen.SpawnPoint.transform.rotation; }
            else { pos = gen.FallbackSpawnPosition; rot = gen.FallbackSpawnRotation; }
            pos += Vector3.up * 0.05f;

            if (_player != null)
            {
                var existing = _player.GetComponent<CityPlayerController>();
                if (existing != null) existing.Teleport(pos, rot);
                else
                {
                    var cc = _player.GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = false;
                    _player.transform.SetPositionAndRotation(pos, rot);
                    if (cc != null) cc.enabled = true;
                }
                return;
            }

            // The city scene's own overview camera steps aside: the player brings its own.
            foreach (var cam in Object.FindObjectsByType<Camera>())
                if (cam.CompareTag("MainCamera") && cam.gameObject.scene == gen.gameObject.scene)
                    cam.gameObject.SetActive(false);

            if (gen.playerPrefab != null)
            {
                _player = Object.Instantiate(gen.playerPrefab, pos, rot);
                _player.name = gen.playerPrefab.name;
                if (_player.GetComponent<CityPlayerController>() != null && _player.GetComponent<CityPlayerDriver>() == null)
                    _player.AddComponent<CityPlayerDriver>();
            }
            else
            {
                _player = CityPlayerController.CreateDefault(pos, rot).gameObject;
            }
            PlayerSpawned?.Invoke(_player);
        }
    }
}
