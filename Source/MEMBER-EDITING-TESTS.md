# Native QA: member editing and independent two-object picking

Build the patched public package, then run `powershell -ExecutionPolicy Bypass -File Source\test-member-editing.ps1` in its normal licensed Rhino 8 environment. Optional `-Build` and `-Rhino` point to an alternate package/install. The wrapper compiles and starts a standalone C# RhinoCore host, which invokes the same native methods used by the panel commands in a disposable headless document and writes a disposable roundtrip .3dm in the selected build folder. It checks cumulative end/start extensions, split distance and volume, persistent metadata, GUID and unrelated attributes, match settings on a distinct target, and solid cutting with an independent cutter. No user documents are touched.

Interactive release gate (Rhino 8 completed; repeat on other supported hosts as needed):

1. In a metres document create a straight IPE 80 from (0,0,0) to (2,0,0). Extend end 0.5; extend start 0.25; split 1. Expected ranges: [-0.25,0.75] and [0.75,2.50]. Save/reopen; verify both stored lengths are 1 and 1.75, and Edit continues from current routes. Undo/redo must keep attributes and geometry consistent.
2. Select an IPE member before invoking Match settings. After choosing it as source, the target prompt must remain active. Click source again; it must not be accepted. Click a separate SHS member; source must remain unchanged, target must become IPE retaining target route. Repeat without preselection, and cancel at target prompt to confirm no changes. Verify density/rate/anchor changes also persist after save/reopen.
3. Create a separate intersecting solid cutter. Select target before invoking Cut with solid. Verify second prompt remains active; deliberately click target again (must not be accepted), then click cutter. Target is replaced by valid result(s), cutter remains; cancel at second prompt leaves both objects untouched. Repeat without preselection; verify undo/redo.
4. Check a profile edit and a route edit followed by another distance edit to catch other metadata-dependent regressions.

The native interactive selection behavior cannot be validated by headless tests alone.


Release 1.0.2 results: the four automated tests passed on Rhino 7.24.22308.15001 and 8.23.25251.13001. Interactive extend/split, cut and matching prompts, same-object rejection for cut and match, visible native geometry results, Undo/Redo and SaveAs all passed on Rhino 8.23. Interactive Rhino 7 and second-prompt cancellation/preselection variations were not separately verified.
