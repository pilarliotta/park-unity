# The Reimagined Honey Locust Park

**Urban Futures · MFA Design & Technology, Parsons School of Design, The New School**
Professor Anthony Deen · Orange Group: Pilar Liotta, Fan, Ada, Lu

A speculative redesign of Honey Locust Park on East 59th Street, built in Unity and walked through at eye level: a free outdoor gym, a "Keep Moving, NYC!" mural, a bike loop, and new places to sit. This is Pilar Liotta's version of the project, built on Lu's Unity model of the park. It is the version presented in class. *Work in progress.*

## Watch the walkthrough (no Unity needed)

[![Walkthrough video](Docs/images/walkthrough-poster.jpg)](https://pilarliotta.com/#honeylocust)

**[Watch the 3-minute walkthrough and see the full project → pilarliotta.com/#honeylocust](https://pilarliotta.com/#honeylocust)**

## Views

| | |
|---|---|
| ![The outdoor gym and mural](Docs/images/hero-gym-mural.webp) | ![Gym entrance](Docs/images/gym-entrance.webp) |
| The outdoor gym and the "Keep Moving, NYC!" mural | Gym entrance |
| ![Garden path](Docs/images/garden-path.webp) | ![Centre aisle](Docs/images/garden-aisle.webp) |
| Garden path | Centre aisle |
| ![Promenade tables](Docs/images/promenade-seating.webp) | ![West arch bench](Docs/images/west-arch-bench.webp) |
| Promenade tables | West arch bench and fountain |
| ![Bike loop](Docs/images/bike-loop.webp) | ![59th Street](Docs/images/street-dog-walker.webp) |
| The bike loop | 59th Street |
| ![Gym sign in the scene](Docs/images/gym-sign-in-scene.webp) | ![Sign design](Docs/images/sign-design.webp) |
| Honey Locust Gym sign, in the park | Sign design |

![Keep Moving, NYC! mural design](Docs/images/mural-design.webp)
*"Keep Moving, NYC!" mural design*

## Credits

- **Pilar Liotta:** mural and gym sign design, fitness court layout, site furniture and people, Unity walkthrough
- **Team:** Pilar · Fan · Ada · Lu (Orange Group). The base Unity park model was built by Lu.
- Some gym equipment models are free, public-domain 3D assets. Human figures from Renderpeople free models.

## About the Unity project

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
