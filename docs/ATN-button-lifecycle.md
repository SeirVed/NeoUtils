# ATN button lifecycle hotfix (28 December 2026)

A dead but active `ImgButton` could loop forever if the mouse was visible and at
least one camera existed. The camera index was advanced only inside the
`alive` branch. Quick Stack hid its button during barter without clearing
`active`, making ATN reproduce the hang.

The two-part fix returns immediately at each iteration if the button is dead
(including if an earlier callback killed it), and synchronizes the Quick Stack
button's active, visible and alive states on creation and every update.

For engine builds, run `source/apply_button_lifecycle.py imgbutton INPUT OUTPUT`
after the map-center changes and before compiling ImgButton. For a preview
with Quick Stack, also use `quickget` mode on its fragment before insertion.
The script rejects unexpected source anchors rather than guessing. Quick Stack
is not part of the tagged v0.2.11 build.

A targeted AVM2 patch of the local preview changed exactly three method bodies
(out of 6,034). Runtime fixture tests passed dead-but-active, live active,
and hide/revive cases. ATN entry was confirmed by a player on that patched
preview. Detroit and fresh public package verification remain separate tests.
The source changes are recorded here for the next build; no packaged release
or game executable is supplied by this commit.
