# Third-party notices

The achievement data snapshot and save-file structure are derived from
[`Zamiell/isaac-save-viewer`](https://github.com/Zamiell/isaac-save-viewer),
copyright its contributors and licensed under GPL-3.0. A copy of that license is
included at `third_party/isaac-save-viewer.LICENSE`.

Achievement names, unlock conditions, reward targets, and the achievement icon
filenames are based on the community-maintained
[`Data:Achievement.tabx`](https://isaac.huijiwiki.com/wiki/Data%3AAchievement.tabx)
snapshot from the Isaac Chinese Huiji Wiki. Original Huiji Wiki text is offered
under [CC BY-NC-SA 3.0](https://isaac.huijiwiki.com/wiki/MediaWiki%3ALicenses).

The 1–637 achievement icon files in `public/achievement-icons` are vendored from
the `Zamiell/isaac-save-viewer` mirror, whose README records the Isaac Wiki as
their source. The Repentance+ 638–641 achievement icons are converted from the
public Steam achievement artwork. File-level rights follow the original file
pages and game assets remain the property of their respective rights holders.
This repository is a non-commercial fan project.

Priority recommendations are maintained in
`scripts/vendor/priority-research.json`; source links are preserved there for
review and are not shown as strategy endorsements in the card interface.

The English and Simplified Chinese object names in
`src/data/console-objects.json` are a normalized factual snapshot of the
community-maintained [`External Item Descriptions`](https://github.com/wofsauge/External-Item-Descriptions)
name tables at revision `b6010e390ef2f429d4d4659974a5d505fba89b43`. The snapshot contains only
object IDs and names needed to construct console commands; descriptions and
other mod code are not included. Chinese translation credits in that project
name Xheepey87 and frto027.

Console command syntax, stage variants, and room identifiers are based on the
community-maintained [Debug Console documentation](https://bindingofisaacrebirth.wiki.gg/wiki/Debug_Console).
