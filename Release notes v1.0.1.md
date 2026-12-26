# BlackFox Profile Builder Rhino 1.0.1

- Adjustable nonnegative axis clearance in model units for Revolve and Grasshopper; zero preserves established placement.
- Native signed sweeps (−360 to +360 degrees, nonzero), respecting exact positive clearance without silently moving the axis.
- More helpful errors for axis-contact geometry.
- Existing Grasshopper component IDs and input order retained; the optional fifth input also upgrades a serialized old component.
- Official public catalog unchanged: 10,531 profiles. All generated valid native straight closed Breps on both Rhino 7.24 and 8.23. 120 native revolve regression cases passed per host. Actual old GH component archive upgraded and solved with expected volume.
- Legacy Rhino6.8 preview rebuilt against official McNeel NuGet SDK. Native Rhino6 testing remains pending; backported source passed Rhino7 native tests.