using UnityEngine;
using UnityEngine.InputSystem;

namespace SeasonsOfGrooves
{
    /// Satu-satunya pintu input game (Input System baru). Semua skrip membaca aksi dari sini, tidak ada yang
    /// membaca Keyboard/Mouse langsung, sehingga semua kontrol bisa di-remap.
    ///  - Aset: slot Input Actions di GameBootstrap (isi dengan Input/SeasonsOfGrooves.inputactions),
    ///    kosong = bawaan dari kode (DefaultInputActions, isinya sama).
    ///  - Aset di-instantiate, jadi remap saat runtime tidak mengubah file aset.
    ///  - Remap disimpan di PlayerPrefs (SaveOverrides) dan dimuat otomatis saat start.
    public class GameInput : MonoBehaviour
    {
        const string PrefsKey = "sog.bindings";

        public InputActionAsset Asset { get; private set; }

        // Map "Gameplay"
        public InputAction Point, Interact, SpeedToggle, SaveGame, LoadGame, LoadAuto;
        /// Opsional: turun/naik satu tingkat kecepatan. null bila aset input lama belum punya aksi ini.
        public InputAction SpeedDown, SpeedUp;
        // Map "Camera"
        public InputAction Move, Vertical, Fast, LookHold, Look, OrbitModifier, PanHold, Zoom, FocusSpirit;
        // Map "Debug"
        public InputAction DebugNextSeason, DebugSpawn, DebugIgnite, DebugWeather;

        public void Init(InputActionAsset asset)
        {
            Asset = asset ? Instantiate(asset) : InputActionAsset.FromJson(DefaultInputActions.Json);
            LoadOverrides();

            Point = Get("Gameplay/Point");
            Interact = Get("Gameplay/Interact");
            SpeedToggle = Get("Gameplay/SpeedToggle");
            SpeedDown = Asset.FindAction("Gameplay/SpeedDown", false);
            SpeedUp = Asset.FindAction("Gameplay/SpeedUp", false);
            SaveGame = Get("Gameplay/SaveGame");
            LoadGame = Get("Gameplay/LoadGame");
            LoadAuto = Get("Gameplay/LoadAuto");

            Move = Get("Camera/Move");
            Vertical = Get("Camera/Vertical");
            Fast = Get("Camera/Fast");
            LookHold = Get("Camera/LookHold");
            Look = Get("Camera/Look");
            OrbitModifier = Get("Camera/OrbitModifier");
            PanHold = Get("Camera/PanHold");
            Zoom = Get("Camera/Zoom");
            FocusSpirit = Get("Camera/FocusSpirit");

            DebugNextSeason = Get("Debug/NextSeason");
            DebugSpawn = Get("Debug/SpawnIntruder");
            DebugIgnite = Get("Debug/Ignite");
            DebugWeather = Get("Debug/Weather");

            Asset.Enable();
        }

        InputAction Get(string path) => Asset.FindAction(path, true);

        void OnDestroy()
        {
            if (Asset) { Asset.Disable(); Destroy(Asset); }
        }

        // ------------------------------------------------------------ remap
        public void LoadOverrides()
        {
            string json = PlayerPrefs.GetString(PrefsKey, "");
            if (!string.IsNullOrEmpty(json)) Asset.LoadBindingOverridesFromJson(json);
        }

        public void SaveOverrides()
        {
            PlayerPrefs.SetString(PrefsKey, Asset.SaveBindingOverridesAsJson());
            PlayerPrefs.Save();
        }

        public void ResetOverrides()
        {
            Asset.RemoveAllBindingOverrides();
            PlayerPrefs.DeleteKey(PrefsKey);
        }

        /// Remap interaktif satu binding: tekan tombol baru (Esc = batal). Hasil langsung disimpan.
        /// Untuk gerakan WASD, bindingIndex = indeks bagian komposit (action.bindings).
        /// Untuk UI siap pakai, lihat sample "Rebinding UI" pada paket Input System.
        public void StartRebind(InputAction action, int bindingIndex, System.Action<bool> done = null)
        {
            action.Disable();
            action.PerformInteractiveRebinding(bindingIndex)
                .WithCancelingThrough("<Keyboard>/escape")
                .OnComplete(op => { op.Dispose(); action.Enable(); SaveOverrides(); done?.Invoke(true); })
                .OnCancel(op => { op.Dispose(); action.Enable(); done?.Invoke(false); })
                .Start();
        }
    }
}
