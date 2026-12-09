# Honey Locust Park

This editable Unity project models the proposed redesign of Honey Locust Park at East 59th Street and First Avenue in New York City. The scene includes the bridge and surrounding streets, gardens, a raised deck and stairs, bicycle parking, and outdoor fitness equipment.

## Open the scene

1. Clone this repository to your computer.
2. In Unity Hub, choose **Add → Add project from disk** and select the repository root, which contains `Assets`, `Packages`, and `ProjectSettings`.
3. Open the project with **Unity 6000.6.12f1**. Once Unity finishes importing the assets, double-click the [HoneyLocustPark scene](Assets/Scenes/HoneyLocustPark.unity) in the Project window.
4. Click **Play** to explore the park in first person. The camera is set to an eye height of 64 inches (1.6256 meters).

| Action | Control |
|---|---|
| Walk | W, A, S, D |
| Look around | Move the mouse |
| Walk faster | Hold Shift while walking |
| Return to the starting point | R |
| Release the mouse cursor | Esc |
| Capture the cursor again | Click the Game view |

## Edit and build

Edit the park directly in the scene. Meshes, materials, and textures are in `Assets/Park`. The first-person controller and walkthrough scripts are in `Assets/Scripts`. The `Conversion` folder contains the data used by the editor’s reimport tools and the route used for the recorded walkthrough.

On Windows, choose **Honey Locust Park → Build Windows walkthrough** to create the standalone application. Unity saves the build in a `Walkthrough` folder alongside the project folder.
