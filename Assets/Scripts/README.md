# Seasons of Grooves – Scripts

Semua script gameplay (folder ini) bersifat BARU. File project yang sudah ada tidak diubah.

## Cara pakai (1 menit)
1. Buka `Assets/Scenes/SampleScene`.
2. Buat GameObject kosong -> tambahkan komponen **GameBootstrap**.
3. (Opsional) isi slot `Tree Prefab` dengan `Assets/Prefabs/Tree.prefab`.
4. Play. Klik kiri pada petak. Tombol debug: N musim, V gelombang, F bakar pohon.

Slot yang kosong otomatis diganti placeholder (kapsul/primitif), jadi bisa langsung dimainkan.

## Struktur modul
- `Grid/`     HexCoord, HexTile, HexGrid (geometri + state), TerrainHexBinder (satu-satunya pintu ke Terrain)
- `Core/`     GameConfig (angka tuning), SeasonProfile + SeasonManager, GameBootstrap (perakit)
- `Gameplay/` TreeActor, GardenService (aturan), FireSystem, Intruder + Arsonist/Gnawer, IntruderSpawner
- `Player/`   PlanterController, IPlanterAvatar (+ Animator & placeholder)
- `UI/`       GameHud (debug, boleh dihapus)

## Titik tempel aset sendiri
| Aset | Tempat |
|---|---|
| Karakter penanam | `GameBootstrap.planterPrefab`. Punya Animator -> otomatis `AnimatorPlanterAvatar` (Bool Moving, Working; Trigger Clear, Plant, Water, Shoo). Atau tulis class sendiri yang mengimplementasikan `IPlanterAvatar`. |
| Hewan/intruder | `IntruderDefinition.prefab` (Create > Seasons of Grooves > Intruder Definition). Punya Animator -> `IntruderAnimatorDriver` (Bool Moving, Attacking, Fleeing). |
| Perilaku hewan baru | Subclass `Intruder` (CanTarget + Attack), tambah entri di enum `IntruderKind` dan di `IntruderSpawner.AddBehaviour`. |
| Pohon | `GameBootstrap.treePrefab` (memakai `TreeVisual`) |
| Semak / sisa pohon / api | `overgrownPrefabs`, `residuePrefab`, `fireEffectPrefab` |
| Musim | Create > Seasons of Grooves > Season Profile; isi array `seasons` |

## Terrain
`TerrainHexBinder` meratakan terrain di bawah tiap hex (opsional), mengikuti kontur untuk overlay,
dan bisa mengecat splatmap per state (isi `layer*` di GameConfig dengan index Terrain Layer; -1 = mati).
TerrainData diklon saat Play sehingga asset terrain asli tidak berubah.
