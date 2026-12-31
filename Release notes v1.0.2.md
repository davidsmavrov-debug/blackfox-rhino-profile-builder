# BlackFox Profile Builder Rhino 1.0.2

Maintenance release correcting three issues identified while recording the native tutorial.

- Extend start/end and split now persist the updated recipe, so subsequent edits use the current route rather than the original length. Member identity and unrelated attributes are preserved; metadata is checked and the edit is rolled back on failure.
- Match settings waits for a distinct target, rather than silently reusing the source.
- Cut with solid waits for a distinct cutter, rather than reusing the selected target.
- Public catalog (10,531 sections), native geometry engine, and Grasshopper component identifiers and input order remain unchanged.
- Rhino 7.24 and 8.23 native verification: all four automated cumulative extends/split, distinct Match and Cut, stored metadata and save/reopen tests passed on each release build. Interactive tutorial validation and Undo/Redo for all three corrected operations passed on Rhino 8.23 with the same code before the version bump.
- Rhino and Grasshopper video tutorials are accessible from the shared Help tab, the Grasshopper editor menu and the public documentation.
- Existing Rhino 6 legacy preview remains at 1.0.1; no new Rhino 6 build claimed.

The native interactive checks specifically verified that selecting the same source/target again did not dismiss the second-object prompt. See Source/MEMBER-EDITING-TESTS.md.