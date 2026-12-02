# Review the joint annotation of `player_male_v3_rigged`

The model is conditioned on two things decided here: a **label** for every joint,
from one anatomical vocabulary shared by all training assets, and a **facing pair**,
the two joints that say which way the asset faces. The labels and pair in
`annotation.json` come from the annotation step (rules and a lookup of reviewed
training rigs, or an LLM). Check them now: they are easy to fix here and invisible
in the finished `cond.npy`.

- 22 joints, 0 flagged (`"check": true`).
- Facing pair: `bone_18` / `bone_14`
- `annotation_preview.png`: left, the rest pose with the pair (red right, blue left)
  and the forward direction it gives (green arrow); right, every joint as
  `[index] label`.

## What to check

1. **Labels** (`joints[].label`). Flags catch the obvious cases only; read the whole
   list against the raw names and the hierarchy (`parent`).
   - Form: `[Left |Right ][Qualifier ]Part[ End]`, with parts from
     `vocabulary.parts`: `Left Thigh`, `Right Front Leg`, `Left Index Finger End`.
   - **Left and Right are the asset's own sides**, as seen by the character, not by
     the viewer.
   - No numbers: every joint of a chain takes the same label (`Spine`, `Spine`,
     `Spine`), and a chain's last joint may add `End` (`Tail End`).
   - `Bone` only for joints that are not body parts (props, helpers).
   - `source` says where a label came from: `template` (a training rig with the same
     bone tree) and `names` (bone names whose reviewed label is consistent) are
     usually right; `rule` labels deserve the closer look.
2. **Facing pair** (`face_pair`). Two joints side by side, the asset's right one in
   `right`: preferably the thighs, else the shoulders or the upper legs. Candidates the labels offer: `bone_18` / `bone_14` (Thigh), `bone_10` / `bone_6` (Shoulder), `bone_11` / `bone_7` (Upper Arm), `bone_12` / `bone_8` (Forearm), `bone_19` / `bone_15` (Shin), `bone_13` / `bone_9` (Hand).
   For a body with no left / right (snake, fish, worm) give a head / tail pair, the
   head end in `right`, and set `body_axis` to true. Leave both empty only if no pair
   makes sense: the asset then keeps its authored facing.
   The green arrow must point where the asset faces. If it points backwards, the
   rig's Left / Right names are mirrored: swap `right` and `left`, and the sides of
   the labels.

Edit only `label`, `face_pair.right`, `face_pair.left` and `face_pair.body_axis`
(`true` or `false`). Never change `raw` names and keep `format`; the other fields
are information, ignored when loading.

## Continue

```bash
python -m data_process.rig_preprocess run --input '/mnt/c/Users/woo/Desktop/코딩/app01/art/rigged/player_male_v3_rigged.glb' --output_dir '/mnt/c/Users/woo/Desktop/코딩/app01/art/unimate/player_male_v3_s1/asset' --profile general --annotation '/mnt/c/Users/woo/Desktop/코딩/app01/art/unimate/player_male_v3_s1/asset/annotation.json'
```

The file is validated first (every joint labelled, the pair two joints of the asset
that define a facing); the run then builds `cond.npy`, the canonical GLB and
`preview.png` from it. To check an edited file before building, add `--review` to
the command: the review files, `annotation.json` included, are written again from it
(fields you added are dropped).

## Asking an LLM or a coding agent

Give it `annotation.json` (and `annotation_preview.png` if it reads images) with:

> This is the joint annotation of a rigged 3D asset for a motion model. Check every
> joint's `label` against its raw name, its parent and its place in the hierarchy, and
> correct wrong ones using only the form and parts in `vocabulary` and the asset's own
> left / right; the joints with `"check": true` list reasons. Then check
> `face_pair`: two side-by-side joints, the asset's right one first, preferably the
> thighs (for a limbless body a head / tail pair with `body_axis: true`). Change only
> `label` values and the `face_pair` fields, keep every `raw` name and the JSON
> structure, and return the whole corrected file.

Save the answer over `annotation.json` and continue.
