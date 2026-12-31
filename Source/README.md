# BlackFox Profile Builder 1.0.2

Free and open-source Yak package for Rhino and Grasshopper on Windows, built against Rhino 8.23.

## Install

1. Close Rhino. Install only one edition of BlackFox Profile Builder at a time; the public and other editions share component identifiers for Grasshopper document compatibility.
2. Run the following in PowerShell, replacing the example path with the path to your downloaded package.

   ```powershell
   & "C:\Program Files\Rhino 8\System\Yak.exe" install "C:\Downloads\blackfox_profile_builder_public-1.0.2-rh8_23-win.yak"
   ```

3. Start Rhino. Click the **Profile Builder** toolbar icon or run `BlackFoxProfileBuilder`. The toolbar button can be docked with Rhino toolbars. In Grasshopper, click **Profile Builder** in the editor menu to open the same window, or use the components on the **BlackFox** tab.

## Video tutorials

- [BlackFox Profile Builder for Rhino](https://youtu.be/F2wWInqTHY8)
- [BlackFox Profile Builder for Grasshopper](https://youtu.be/BLYa10ZxqOE)

Both links are also available in the Profile Builder **Help** tab and the Grasshopper editor's **Profile Builder Tutorials** menu.

## Build and edit solids

Choose a library on the left, such as **Europe · IPE**, and then select **IPE 200** from its profile list. Profiles are ordered from smallest to largest by physical section dimensions (largest envelope dimension, then smaller dimension, then area); AISC beams and fractional designations use nominal dimensions and weight or wall thickness. Search narrows the current library by designation, family, or standard. The section preview and workflow tabs follow the selected profile. The public catalog contains 10,531 documented international standard and stock profiles across 83 libraries, matching the public IngeTrazo and SketchUp editions. Set the anchor, cross-section scale, rotation, mirror and offsets, then draw a straight or multi-segment route, or select an existing Rhino curve. The Build tab also creates a 2D reference section or revolves a section around an axis in the XY plane.

Use the Build on layer selector at the top to choose a target Rhino layer, or keep Current layer (automatic). New members, assemblies, stamped sections and revolutions go onto that layer. The tool returns native closed Breps for 3D geometry. Rhino can select, section, measure and boolean these solids using its normal commands. Catalog line and arc outlines are retained as native curves; circular sections are native circles. Well-sampled steel fillets are fitted to native arcs when the result remains a valid planar region. Registered native 3DM curves retain their original curvature. Straight and mitered members have clean Brep faces and revolutions use native surfaces. Curved route paths are still sampled into miter stations. Avoid tight corners, large offsets, or sections that cross a revolve axis. Enter cross-section offsets and assembly placement values in millimeters. Rhino and Grasshopper automatically detect the active model units and convert generated geometry to those units. Catalog section dimensions and fields explicitly labelled mm stay in millimetres, regardless of the model unit system; Rhino paths and split/extend distances use document units. The Profile Builder window title identifies the detected model units.

Use **Members** to replace the section or route, match settings from another member, split at a route distance, or extend an open route. Plane trims and solid cutters create finished solids. Split and extend distances use the document units.

## Create and share a custom library

Create a local folder with the name you want in the catalog. In **Libraries**, choose **Add library folder** once. Rhino and Grasshopper then list the folder's `.3dm` profiles as **Folder / File name**. Keep the folder available at the same path.

To create a section inside Rhino, select the registered folder and choose **Save profile as 3DM**. Pick one closed planar outer curve and any closed inner loops for holes. Name the file after the section. You can also prepare a Rhino file directly with closed coplanar curves or one planar face. Rhino model units are read from the file. For a profile you author in world XY, locate the intended insertion point at the origin.

Grasshopper users can use the registered catalog or pass custom section curves to the solid member component.

## Place assemblies and export quantities

Set the rail section on **Build**, then use **Assemblies** to configure rail count, spacing, elevation and setbacks. To add repeating parts, provide a separate `.3dm` containing closed Breps or solid extrusions. Put the insertion point at the file origin and align the part's forward direction to +X. The tab controls spacing, offsets, placement at endpoints or corners, and orientation. Save an XML recipe to reuse assembly settings. Paths and repeating part files remain separate inputs.

**Quantities** measures the selected solids and exports CSV. Generated members also report route length, and can report mass and cost from the density and per-meter rate entered on Build.

For the Solid Profile Assembly component, connect a standard Grasshopper Value List to L (Library) and another to R (Rail Profile). The first populates the available libraries; changing it updates the second with the size-sorted profiles in that library. The lists are populated by the plugin on a fresh install. Existing full catalog designation inputs still work. Use separate lists for each input.

In Grasshopper, the **BlackFox** tab includes **Profile Catalog**, **Profile Section**, **Solid Profile Member**, **Revolve Solid Profile**, **Solid Profile Assembly**, and **Solid Quantities**.

## License

BlackFox Profile Builder is GPL-3.0-only. The corresponding source archive contains reproducible build instructions, public catalog JSON/TSV, and third-party data notices. Fork and modify it under GPL-3.0-only.

## Sources

MetalGuide is a dimensional reference for independently generated GOST CAD outlines; no open-data or redistribution licence for its compiled tables is claimed. See the expanded GOST source attribution in Standardized SOURCES.md. GPL-3.0-only applies to BlackFox original code and contributions, not third-party rights.

See Standardized SOURCES.md and Standardized LICENSES.txt. The documented geometry and third-party data sources are included with the release. Geometry is CAD reference data; verify actual dimensions, material properties and structural suitability.


GOST expansion: 5,235 validated sections from 25 series. 123 matching GOST R 57837-2017 I/H sections replaced by identical dimensional designations in current GOST 35087-2024. The catalog retains exact published edition labels.

## Verification

All 10,531 public sections generated valid native closed Breps in Rhino 8, zero failures. Native straight, miter, revolve, actual model unit tests and dependent Grasshopper Value Lists passed. Windows Rhino 7.24 and 8.23 builds; other platforms have not been independently tested.

Created by David Mavrov, with development assistance from ChatGPT and Codex (OpenAI).

## 1.0.1: Revolve axis clearance

After choosing the rotation axis and signed sweep angle, enter the nonnegative radial gap from the nearest section boundary to the axis in current Rhino model units. The Grasshopper Revolve component exposes the same optional Axis clearance input; zero preserves the historical placement. If contact at zero prevents valid closed geometry, enter a positive gap greater than the document absolute tolerance. Positive or negative sweeps use native smooth surfaces, not segmented approximations. The specified gap is never silently altered.

Native Rhino 7.24 and 8.23 validation for v1.0.1: every catalog section (10531 in this edition) yielded a valid closed native straight Brep; 120 offset, signed sweep, unit-scale and invalid-input regression checks passed on each host. An original saved four-input Grasshopper Revolve component upgraded to five inputs and produced one valid closed solid with the exact requested clearance in Rhino 8.


## 1.0.2: Member editing reliability

- Sequential Extend and Split now persist updated member recipes, keeping native geometry and metadata in sync after each operation.
- Match settings and Cut with solid now require distinct second objects; the source or target cannot be inadvertently selected again.
- Updated member recipes preserve independent object IDs, unrelated attributes and physical route lengths; native Undo and Redo remain available.
- Catalog data and Grasshopper component IDs/inputs are unchanged. Existing files remain compatible.
- See the native regression and interactive checklist in Source/MEMBER-EDITING-TESTS.md.
