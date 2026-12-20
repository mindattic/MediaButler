---
codex: 1
project: MediaButler
code: MB
layer: stories
status: living
updated: 2026-10-03
---
<!-- GENERATED from MindAttic.Tickets/data/Tickets.db by `tickets db render`. Do not edit: this file is rewritten from the database; change stories and tickets with the tickets CLI. -->

# MediaButler — User Stories
> ✅ done (shipped & tested) · 🟡 partial · ⬜ planned. Every ✅ cites the test.

## Epic A — Classify a messy library
- **MB-US-A1 ✅** As an operator, I can point MediaButler at a folder of dumps and have each
  top-level folder classified (Movie / TvSeason / MultiSeasonParent / Empty / Extras / Unknown),
  so I know what the pipeline will do. *Given a pathological library, When I scan, Then every
  input folder is classified as expected.* *(verified by
  `Scanner_classifies_every_pathological_case_as_expected`, `MediaScannerTests.*`.)*
- **MB-US-A2 ✅** As an operator, dirty release names are cleaned to FileBot-friendly stems —
  index/group prefixes stripped, separators normalised, season/movie shapes recognised — so the
  long tail of weird names survives. *(verified by
  `ParseSingleSeason_extracts_show_and_season`, `ParseMovie_extracts_title_and_year`,
  `ParseMultiSeasonParent_recovers_show_name`,
  `Normalize_collapses_separators_and_strips_index_prefix`, `LooksLikeMultiSeason_detects_range_or_complete_series`.)*
- **MB-US-A3 ✅** As an operator, year-in-title movies (`Blade Runner 2049`, `Wonder Woman 1984`,
  `1917`) and year-prefixed titles (`1917 (2019)`) keep their titles, so the year isn't eaten as a
  release year. *(verified by
  `ParseMovie_prefers_parenthesised_year_over_bare_leading_year`,
  `ParseMovie_respects_title_year_overrides`.)*
- **MB-US-A4 ✅** As an operator, `Extras`/`Specials`/`Bonus` are recognised as companion content,
  not movies, so they're never reorganised. *(verified by
  `Extras_subfolder_at_root_is_classified_as_Extras`,
  `Extras_folder_without_video_is_classified_Extras_not_Empty`.)* See [#MB-LAW-4](BIBLE.md#MB-LAW-4).
- **MB-US-A5 ✅** As an operator, a "collection husk" folder (e.g. `Studio.Ghibli/` holding
  `Spirited.Away.2001/`, `Howl's.Moving.Castle.2004/`) is recognised as `MovieCollection` and NOT
  mis-classified as a movie, so FileBot is never asked to match a studio name against a movie
  database and fail. *(verified by `Collection_husk_with_two_year_folders_classifies_as_MovieCollection`,
  `Collection_husk_with_only_one_year_sub_dir_does_not_classify_as_MovieCollection`,
  `Collection_husk_sub_dirs_without_video_do_not_count_toward_collection`.)*

## Epic B — Rename & canonicalize (local)
- **MB-US-B1 ✅** As an operator, a live rename produces the canonical folder name
  (`Better Call Saul - Season 05`, `Heat (1995)`). *(verified by
  `Live_rename_produces_the_canonical_folder_name`.)*
- **MB-US-B2 ✅** As an operator, re-running on an already-canonical library is a no-op, so the
  pipeline is idempotent. *(verified by `Idempotent_run_no_ops_when_folder_already_canonical`,
  `Pipeline_re_runs_are_idempotent_on_an_already_organized_library`.)* See [#MB-LAW-2](BIBLE.md#MB-LAW-2).
- **MB-US-B3 ✅** As an operator, multi-season parents have their seasons hoisted and counted;
  a loose episode at the parent is filed into its OWN season (never a wrong one), and an
  unparseable loose video stays put and is flagged. *(verified by
  `Multi_season_parent_hoists_seasons_and_records_count`,
  `Loose_episode_at_multi_season_parent_is_filed_into_its_OWN_season`,
  `Unparseable_loose_video_at_multi_season_parent_stays_and_is_flagged`.)*
- **MB-US-B5 ✅** As an operator, each movie sub-folder inside a collection husk is hoisted to the
  source root (renamed to `{Title} (YYYY)/`), the husk is deleted, and each hoisted folder is then
  processed by FileBot individually — so films like "Spirited Away" and "Howl's Moving Castle" in a
  `Studio.Ghibli/` husk are renamed, receive artwork, and have their folder names synced. *(verified
  by `MovieCollection_hoist_moves_sub_folders_to_source_root_and_deletes_husk`,
  `MovieCollection_hoist_dry_run_leaves_disk_untouched_but_counts_hoisted`,
  `HoistMovieCollections_pre_pass_hoists_collection_and_leaves_normal_movies_untouched`.)*
- **MB-US-B4 ✅** As an operator, an empty disguised folder is deleted, but only below the byte
  safety floor — a large folder with an unknown video extension is surfaced for manual review
  instead. *(verified by `Empty_disguised_folder_is_deleted`,
  `Empty_size_guard_refuses_to_delete_a_folder_that_exceeds_the_threshold`.)* See [#MB-LAW-4](BIBLE.md#MB-LAW-4).

## Epic C — FileBot enrichment
- **MB-US-C1 ✅** As an operator, TV is renamed via TheTVDB and movies via TheMovieDB with the
  correct FileBot args (MOVE live, TEST in dry-run). *(verified by
  `BuildRenameTvArgs_uses_MOVE_in_live_mode`, `BuildRenameTvArgs_uses_TEST_in_dry_run`,
  `BuildRenameMovieArgs_uses_TheMovieDB_and_year_format`.)*
- **MB-US-C2 ✅** As an operator, artwork is fetched with the right scripts (`fn:artwork.tvdb` for
  TV, generic `fn:artwork` for movies, working around the 5.2.1 `artwork.tmdb` bug). *(verified by
  `BuildFetchTvArtworkArgs_invokes_artwork_tvdb_script`,
  `BuildFetchMovieArtworkArgs_uses_generic_artwork_script`.)*
- **MB-US-C3 ✅** As an operator, subtitle fetches pass OpenSubtitles creds by `@path` (never raw),
  omit them gracefully when absent, and report a 401 instead of crashing. *(verified by
  `BuildGetSubtitlesArgs_emits_at_path_references_not_raw_secrets`,
  `BuildGetSubtitlesArgs_omits_creds_when_files_missing`,
  `LooksLikeAuthFailure_detects_invalid_credentials_message`.)* See [#MB-LAW-7](BIBLE.md#MB-LAW-7).

## Epic D — Move to Plex layout
- **MB-US-D1 ✅** As an operator, renamed TV lands at `M:\TV\<Show> - Season XX\...` (flat, no per-show container) and movies at
  `M:\Movies\<Title> (YYYY)\...`. *(verified by
  `RenameThenMove_lands_every_TV_season_at_Plex_canonical_path`,
  `RenameThenMove_lands_every_movie_at_Plex_canonical_path`.)*
- **MB-US-D2 ✅** As an operator, cross-volume moves are detected and same-volume moves use a
  rename; illegal path characters are sanitized. *(verified by `IsCrossVolume_returns_false_for_same_drive`,
  `SafeMoveDirectory_renames_a_folder_when_target_is_on_the_same_drive`,
  `SanitizeForFs_*` cases in `MoveStageTests`.)*
- **MB-US-D3 ✅** As an operator, when a movie's destination folder already has content, the
  duplicate is auto-resolved by the `duplicateMovieAction` policy: `KeepLargest` (default) keeps
  whichever copy has the larger primary video and deletes the other (audit-logged; existing
  artwork survives a replacement); `flag` restores the classic leave-both-and-ask behaviour; and
  with no comparable video on either side it always falls back to flagging. Overridable per run
  via `--duplicates keep-largest|flag`. *(verified by
  `KeepLargest_incoming_larger_replaces_the_destination_video_and_keeps_artwork`,
  `KeepLargest_incoming_smaller_is_discarded_and_the_destination_untouched`,
  `Flag_leaves_both_copies_and_surfaces_needs_manual`,
  `KeepLargest_without_a_comparable_video_falls_back_to_flagging`,
  `KeepLargest_dry_run_mutates_nothing_in_either_direction`,
  `Duplicates_cli_flag_overlays_the_persisted_setting`.)*

## Epic E — Safety & operability
- **MB-US-E1 ✅** As an operator, dry-run prints `[dry: -> target]` and mutates nothing on disk.
  *(verified by `Dry_run_leaves_disk_untouched_but_still_counts_renames`,
  `DryRun_does_not_mutate_anything_on_disk`.)* See [#MB-LAW-1](BIBLE.md#MB-LAW-1).
- **MB-US-E2 ✅** As an operator, MediaButler refuses to run live when the source overlaps a
  destination (but sibling prefixes don't false-trigger). *(verified by
  `PathOverlaps_detects_identical_and_nested_paths`.)* See [#MB-LAW-3](BIBLE.md#MB-LAW-3).
- **MB-US-E3 ✅** As an operator, `relocate --source M:\Movies` evicts folders in the wrong library
  back to the correct destination. *(verified by
  `Relocate_evicts_a_TvSeason_dropped_into_the_movies_destination`,
  `TvSeason_living_in_MoviesDestination_is_relocated_to_TvDestination`,
  `Movie_living_in_TvDestination_is_relocated_to_MoviesDestination`.)* See [#MB-LAW-5](BIBLE.md#MB-LAW-5).
- **MB-US-E4 ✅** As a cron job, I get exit `0`/`1`/`2` and can treat `2` (needs-manual) as
  actionable. *(verified by `Pipeline_returns_NeedsManual_exit_code_when_only_extras_remain`,
  `Version_subcommand_prints_version_and_exits_zero`, `Unknown_subcommand_returns_nonzero`.)*
  See [#MB-LAW-8](BIBLE.md#MB-LAW-8).
- **MB-US-E5 ✅** As an operator, `mediabutler --version`/`-v` (any argv position) prints the
  version and exits zero. *(verified by `Bare_double_dash_version_resolves_to_version_subcommand`,
  `Short_dash_v_resolves_to_version_subcommand`,
  `Dash_v_in_any_argv_position_still_resolves_to_version`.)*
- **MB-US-E6 ✅** As a cron job, a dry-run over well-formed media exits clean: FileBot's
  exit-1-on-`--action TEST` quirk is recognised as a pass (the `[TEST]` plan lines are the
  success signal), so false errors never mask real ones. *(verified by
  `LooksLikeTestPass_detects_dry_run_plan_lines_despite_exit_1`,
  `LooksLikeTestPass_is_false_when_nothing_was_processed`,
  `LooksLikeTestPass_is_false_for_real_failures`.)*
- **MB-US-E7 ✅** As an agent host (Claude Code, Claude Desktop), I can drive MediaButler over
  the Model Context Protocol: `mediabutler mcp` serves stdio JSON-RPC with `scan` (read-only
  classification), `status` (config snapshot), and `run` (pipeline; dry-run by default, mutation
  only on explicit `dryRun=false`) — the same engine as the CLI and menu (HOUSE-LAW-6).
  *(verified by `Initialize_reports_server_info_and_tools_capability`,
  `ToolsList_exposes_scan_status_run_with_safe_run_default`,
  `Scan_tool_classifies_a_movie_folder`,
  `Run_tool_defaults_to_dry_run_and_mutates_nothing`,
  `Unknown_tool_reports_isError_instead_of_a_protocol_fault`.)*

## Epic I — Real-inbox conversion contract
- **MB-US-I1 ✅** As an operator, every naming variation inventoried from my real inboxes
  (scene-dotted movies, YTS brackets, duplicated years, per-episode folders, flat complete
  collections, website prefixes, `3x09`/`1.09`/`Episode 05`/scene-code episode files, multi-movie
  packs, loose root files) classifies and converts to its Plex-canonical target. *(verified by
  `Scanner_classifies_every_real_world_variation_as_expected`,
  `Full_local_pipeline_lands_every_tv_season_at_plex_canonical_paths`,
  `Full_local_pipeline_lands_every_movie_at_plex_canonical_paths`,
  `ParseEpisode_handles_every_real_world_marker_shape`.)*
- **MB-US-I2 ✅** As an operator, per-episode torrent folders are consolidated into one
  `{Show} - Season XX` folder, sample clips and nfo/txt junk are cleaned up, and no sample ever
  reaches the library. *(verified by `Junk_and_sample_shells_are_cleaned_up_after_consolidation`.)*
- **MB-US-I3 ✅** As an operator, multi-movie packs split into one canonical folder per film.
  *(verified by `Matrix_pack_is_split_into_four_distinct_movies`.)*
- **MB-US-I4 ✅** As an operator, duplicate rips of the same episodes merge when complementary; when
  they truly collide (same name or parsed episode), the `duplicateEpisodeAction` policy resolves
  it: `KeepLargest` (default) keeps whichever copy has the larger video and deletes the other
  (audit-logged, mirroring movies' `duplicateMovieAction`); `flag` restores the classic
  leave-both-and-ask behaviour (exit 2). Never silently overwritten or double-filed either way.
  Overridable per run via `--tv-duplicates keep-largest|flag`. *(verified by
  `DuplicateEpisodeActionTests.*`,
  `True_duplicate_rips_stay_behind_and_are_flagged_for_a_human` (Flag path),
  `ParseEpisodeNumberInSeason_resolves_context_only_shapes`.)*
- **MB-US-I5 ✅** As an operator, partial-download dotfiles (`.parts`) are never touched.
  *(verified by `Dot_parts_partial_download_file_is_ignored_entirely`.)*
- **MB-US-I6 ✅** As an operator, re-runs never touch the destinations and the whole tree reaches
  a strict no-op steady state. *(verified by
  `Reruns_never_touch_destinations_and_sources_converge_to_a_steady_state`,
  `Dry_run_over_all_sources_mutates_nothing_anywhere`.)*

## Epic J — Variation catalog & multi-source
- **MB-US-J1 ✅** As an operator, every run grows a persistent, hand-editable variation catalog at
  `%APPDATA%\MindAttic\MediaButler\variations.json` (sections: movie/tv/music/unknown), seeded as
  a clone of the hardcoded master list; moving an entry between sections pins its category, and a
  corrupted file is never overwritten. *(verified by
  `Records_classified_names_into_sections_and_persists`,
  `Hand_edited_sections_pin_classification_hints`,
  `Corrupted_file_disables_saving_so_user_edits_survive`,
  `Recording_a_name_twice_does_not_duplicate_it`.)*
- **MB-US-J2 ✅** As an operator, music is detected (audio-only folders, or catalog pins) and is
  never deleted as "empty" nor renamed — it moves as-is to MusicDestination when configured.
  *(verified by `Audio_only_folder_is_detected_as_music_without_any_pin`,
  `Scanner_consults_music_pins_so_a_music_folder_is_not_deleted_as_empty`.)*
- **MB-US-J3 ✅** As an operator, one CLI call converts ALL my inboxes:
  `mediabutler run --source M:\Torrents --source D:\Downloads --recursive --tv-dest M:\TV
  --movies-dest M:\Movies --music-dest M:\Music --subtitles --live` — flat collections, loose
  episodes, and every season land correctly across sources. *(verified by
  `Killing_Eve_flat_collection_carries_parsed_loose_episodes`,
  `Full_local_pipeline_lands_every_tv_season_at_plex_canonical_paths`.)*

## Epic F — LLM long tail
- **MB-US-F1 🟡** As an operator, I can enable an LLM fallback so unclassifiable folders get a
  best-guess from a configured Legion provider, off by default. The fallback's behaviour
  (opt-in, non-fatal, JSON extraction) is implemented; there is no test that drives a live or
  mocked Legion call yet — downgraded to 🟡 until one exists. See [#MB-LAW-6](BIBLE.md#MB-LAW-6).
- **MB-US-F2 🟡** As an operator, loose FILES that match no known pattern (no year, no episode
  marker) get a Legion best-guess (`ClassifyFileAsync`: movie → wrapped as `{Title} (YYYY)`,
  episode → consolidated into `{Show} - Season XX`), opt-in via the same `EnableLlmFallback`
  switch and non-fatal on any failure. Implemented in `MediaScanner.TryLlmClassifyFileAsync`;
  🟡 for the same reason as MB-US-F1 (no mocked Legion test yet). See [#MB-LAW-6](BIBLE.md#MB-LAW-6).

## Epic G — GUI shell
- **MB-US-G1 🟡** As a desktop user, I can drive the pipeline from a WPF + BlazorWebView window
  with a live log and a dry-run toggle, meeting WCAG 2.2 AA. FlaUI smoke tests
  (`WpfAppSmokeTests`) and a bUnit + real-Chromium axe-core accessibility scan
  (`MediaButler.Wpf.AccessibilityTests`) both pass clean on Windows desktop (2026-09-25: 5/5 and
  7/7 respectively, zero wcag2a/wcag2aa/wcag22aa violations) but run only on Windows desktop and
  are outside the headless `MediaButler.Tests` gate — 🟡 until a CI/desktop runner proves them
  continuously.

## Priority backlog
1. **MB-US-F1** — add a mocked/recorded Legion test so the LLM fallback can graduate to ✅ (see
   [docs/rfc/0001-llm-fallback-test-strategy.md](rfc/0001-llm-fallback-test-strategy.md)).
2. **MB-US-G1** — wire a CI/desktop runner that executes `WpfAppSmokeTests` and
   `MediaButler.Wpf.AccessibilityTests`, promoting the shell to ✅.
3. Live-integration harness for FileBot + OpenSubtitles (currently arg-construction tests only).
4. Expand `TitleYearOverrides` coverage as new year-in-title releases appear.

## Tickets
> Permanent log of every change and fix — this repo's ticket system. Rows are append-only: never
> delete or reword one; only move its Status (open → closed / wont-do) and fill in Ref. Status is
> a word, not a glyph, so tickets don't count toward the story index. Keep this section last.

| ID | Date | Type | Status | Summary | Ref |
|---|---|---|---|---|---|
| MB-T1 | 2026-10-12 | docs | closed | Start the permanent ticket log in USER_STORIES.md | — |
| MB-T2 | 2026-10-14 | chore | closed | NUnit tests for LegionFallbackParser (MediaButler/Llm/LegionFallbackParser.cs), per RFC 0001: add an injectable transport seam (no live provider, no real credentials) and cover EnableLlmFallback=false returning null for ClassifyAsync and ClassifyFileAsync, ExtractJsonObject pulling the first balanced object out of code fences, prose and an echoed schema, braces and escaped quotes inside string values (Spinal Tap {Live}), unterminated or missing object returning null, kind mapping (movie, tv_season, unknown, titleless returns null), tv_episode only actionable when season AND episode are present, non-numeric year/season ignored, title trimmed, and provider exceptions swallowed to null - the MB-LAW-6 never-rename-wrong contract (MB-US-F1 is still unproven). | MediaButler.Tests/LegionFallbackParserTests.cs (commit 5017ae8) |
| MB-T3 | 2026-10-14 | chore | closed | NUnit tests for SeasonMerger (MediaButler/Pipeline/SeasonMerger.cs) as a unit, not only via the pipeline fixtures: MergeFiles collisions by file name and by parsed episode number, sample videos and junk extensions never merged, subtitle sidecars merged, KeepLargest replacing the smaller existing copy vs discarding an equal-or-smaller incoming copy (with duplicate-replace/duplicate-discard audit ops), Flag counting conflicts and recording one NeedsManual entry, dry-run returning the same Moved/Conflicts counts with nothing touched on disk; TryDeleteShell refusing on a non-sample video, a sample-named video above SampleMaxBytes, and junk above EmptyDeleteSafetyBytes (check refuseReason text), returning true for a missing folder, and not deleting in dry-run - this is the code that deletes user files. | a30b4c5 |
| MB-T4 | 2026-10-14 | chore | open | NUnit tests for AuditLog (MediaButler/Pipeline/AuditLog.cs) with LOCALAPPDATA redirected to a temp dir: each Record call appends exactly one NDJSON line with ts (ISO-8601 o), op, kind, from, to (null allowed) and dryRun; repeated calls reuse the writer and keep appending; FilePath uses the audit-yyyy-MM-dd.ndjson UTC name; a write failure (e.g. the day file locked or the path a directory) is swallowed, increments FailureCount and sets LastFailureMessage; ResetFailureCount clears both and disposes the writer. The pipeline summary's audit-loss warning depends on this counter. | — |
| MB-T5 | 2026-10-14 | chore | open | NUnit tests for FileBotStage (MediaButler/Pipeline/FileBotStage.cs), using a stub FileBot executable or a new seam over the sealed FileBotClient: outcome mapping (exit 0 ok, Processed 0 files treated as already named, dry-run TEST plan lines counted ok, real failure recorded in report.Errors with the last interesting line truncated to 240 chars), SyncFolderToVideo renaming a movie folder to the largest video's stem but skipping when the target exists or in dry-run, SyncTvFolderToEpisodes deriving Show - Season NN from renamed episodes while preserving a year tag and never renaming plain Season NN library folders, subtitles 401 recorded as NeedsManual (not an error) with the credential warning printed once, non-zero subtitle exit recorded as NeedsManual, artwork and subtitles skipped in dry-run, Limit honoured, per-item exceptions recorded without aborting the batch. | — |
| MB-T6 | 2026-10-14 | chore | open | NUnit tests for Pipeline.PipelineRunner orchestration (MediaButler/Pipeline/PipelineRunner.cs): EffectiveSources trims, drops blanks and dedupes case-insensitively ignoring trailing separators, and with Recursive expands ExcludedFolders containers (skipping dot-folders, recursing into nested containers); CombineExit severity (1 beats 2 beats 0); RunStage exit codes 0/1/2 and PathGuard bypass for Relocate and FileBot-only commands; RunFileBotSubtitles returning 0 when subtitles are disabled; RunScan/RunRelocate returning 1 for a missing source. (Clone parity is already covered by PipelineRunnerCloneTests, MB-T28.) | — |
| MB-T7 | 2026-10-14 | chore | wont-do | NUnit tests for CLI flag overlay and verbosity: Commands/BaseSettings.ApplyTo beyond the duplicates flags already tested - --dry-run beating --live, repeated --source replacing SourcePath and ExtraSources (blank entries dropped, values trimmed), bare --recursive vs --recursive=false, --limit ignored when zero or negative, dest overrides trimmed and blanks ignored, --no-guard, --subtitles, and Quiet/Verbose mapping to Verbosity; plus Ui/Status: Quiet suppresses Print/Line/Inline/Item/NewLine except Err and Active colors, Summary always prints, unset Verbosity reads Normal (AsyncLocal isolation), and NO_COLOR or redirected output emits plain text without ANSI escapes. | portfolio reset: container; kept MB-T39 re-parented, MB-T40 wont-do |
| MB-T8 | 2026-10-14 | chore | wont-do | NUnit tests for the WPF shell services (MediaButler.Wpf.UI/Services; MediaButler.Tests already references MediaButler.Wpf.UI): ConsoleCaptureWriter emitting one sink call per completed line across split Write calls, stripping trailing CR and ANSI SGR escapes, buffering partial lines until Flush, ignoring null/empty writes; Wpf PipelineRunner.Run restoring Console.Out/Error even when an action throws, ValidatePaths warning-but-proceeding in dry-run and refusing live when source overlaps a destination (PathOverlaps equal, parent and child, case-insensitive, trailing separator), FixLibrary actions requiring a folder and forcing NoGuard with ExtraSources cleared and Recursive off, Relocate honouring the folder override, and FormatReport capping errors at 20 and manual items at 30 with the and-N-more line. | portfolio reset: container; kept MB-T42 re-parented, MB-T41 wont-do |
| MB-T9 | 2026-10-14 | chore | wont-do | NUnit (bUnit) tests for the Blazor Run/Settings page logic and DialogService (MediaButler.Wpf.UI/Pages/Run.razor.cs, Settings.razor.cs, Services/DialogService.cs): DialogService resolving Confirm/Prompt/Choose with the completed value, falling back to the default when the result type does not match, clearing Current and raising OnChange on Complete; Run page forcing DryRun=true on startup, requiring a LIVE confirmation before Run Full and Move (cancel runs nothing), ignoring clicks while busy or while a dialog is in flight, Fix Library aborting on blank folder or cancelled choice, and capping the log ring at 2000 lines; Settings page OnSave trimming paths, splitting comma lists with empties removed, and defaulting blank SubtitleLanguage to en and LlmProvider to claude. | portfolio reset: container; children MB-T43/T44/T45 wont-do |
| MB-T10 | 2026-10-14 | chore | wont-do | NUnit tests for VariationCatalog seeding and the MasterVariations corpus (MediaButler/Media/VariationCatalog.cs, MasterVariations.cs): Load seeds master entries into an existing file without dropping or reordering user additions and does not duplicate entries the user moved to another section; ResolvePath precedence settings.VariationCatalogPath, then MEDIABUTLER_VARIATIONS_PATH, then DefaultPath; JSON comments and trailing commas tolerated; Record mapping MoviePack to movie, TvEpisode and MultiSeasonParent to tv, Empty/Extras rejected; Save a no-op when nothing new was recorded; and a data-driven regression test running every MasterVariations.Movie and Tv folder-style entry through NameParser to assert it classifies into its own category, so parser changes cannot silently break known real-world release names. | portfolio reset: container; MB-T46/T47 re-parented |
| MB-T11 | 2026-10-14 | fix | closed | PipelineRunner.Clone (per-inbox settings copy) drops TvdbIdOverrides and TmdbIdOverrides, so CLI runs ignore your TVDB/TMDB ID overrides (found by the test-gap audit; MB-T6 tests it) | already done: f82b562 (MB-T28) PipelineRunner.Clone keeps TvdbIdOverrides/TmdbIdOverrides |
| MB-T12 | 2026-10-15 | chore | closed | Remove duplicate command copies (/deploy, /quickload, /quicksave) now centralized at the user level (~/.claude/commands) | M.FLOW-T14 |
| MB-T13 | 2026-10-16 | chore | closed | install.ps1 adds this repo's 8 .prose/commands stubs for the shared global commands, so any LLM client finds them | mindattic-agent-standard/install.ps1 run 2026-10-16 |
| MB-T14 | 2026-10-16 | chore | closed | Bug hunt: run an exhaustive /bughunt over the whole repo and fix every real bug found (each fix under its own fix ticket), then hunt again; close this only when a full pass finds nothing | 61f47091f5662e423cbf08afd139a78fc45c0185 |
| MB-T15 | 2026-10-16 | chore | wont-do | Run the full unit test suite and fix every failure (each under its own fix ticket) until it passes; put the passing run in --ref. No test project: close this wont-do saying so | portfolio reset: open-ended whole-suite rerun loop |
| MB-T16 | 2026-10-16 | chore | wont-do | Clean up code and docs: remove dead code, stale comments and outdated or duplicated docs, and simplify where behaviour doesn't change (/simplify); tests stay green | portfolio reset: open-ended repo-wide cleanup |
| MB-T17 | 2026-10-16 | docs | wont-do | Bring README.md up to date with the code as it is now (what it is, setup, usage, commands, current state), following codex-standard/README-STYLE.md; README.htm regenerated if the repo has one | portfolio reset: README rewritten 2026-11-26 (10bfc7c, ef9f356); release-docs task covers the rest |
| MB-T18 | 2026-10-16 | docs | closed | Update USER_STORIES.md | — |
| MB-T19 | 2026-10-19 | chore | wont-do | Convert tracked source files to LF line endings via .gitattributes, per HOUSE-LAW-13 (low priority) | — |
| MB-T20 | 2026-10-20 | docs | closed | Publish MediaButler docs to GitHub Pages via the shared Agency DocFX pipeline: run adopt-docs-site.ps1 (README.md as home page, docs/*.md as articles, API reference only where the code builds in CI), enable Pages with build_type=workflow, set the repo homepage URL, retire tools/build-readme.ps1 and README.htm, confirm the docs Actions run is green and https://mindattic.github.io/MediaButler/ returns 200. Depends on MAT-T8. | — |
| MB-T21 | 2026-10-22 | docs | closed | Update USER_STORIES.md | — |
| MB-T22 | 2026-10-24 | docs | closed | Update USER_STORIES.md | — |
| MB-T23 | 2026-10-30 | feature | wont-do | Extract MediaButler's settings into a Vault Dashboard settings-tab package | superseded by Epic E redesign: target MindAttic.Vault.Desktop, not Vault Dashboard |
| MB-T24 | 2026-10-30 | chore | wont-do | Remove MediaButler's own settings page and wire its cog to open Vault Dashboard instead | superseded by Epic E redesign: target MindAttic.Vault.Desktop, not Vault Dashboard |
| MB-T25 | 2026-10-30 | feature | wont-do | Extract MediaButler's settings into a native WPF settings-tab package for Desktop | withdrawn: plan rejected by owner 2026-10-31, see M.VALT-T26 |
| MB-T26 | 2026-10-30 | chore | wont-do | Remove MediaButler's own settings page/window, wire its cog to MindAttic.Vault.Desktop | withdrawn: plan rejected by owner 2026-10-31, see M.VALT-T26 |
| MB-T27 | 2026-10-31 | feature | closed | LAMP: move MediaButler's app-level settings and keys to MindAttic.Vault.Desktop (manifest, LoadOrSeed, shared named keys, cog opens Vault) | ea6d56a MediaButlerSettingTests MediaButlerLampTests |
| MB-T28 | 2026-10-31 | fix | closed | Pipeline runs ignore TvdbIdOverrides/TmdbIdOverrides: PipelineRunner.Clone drops both dictionaries, so FileBot never gets the --q {id} override | f82b562 PipelineRunnerCloneTests |
| MB-T29 | 2026-10-31 | fix | closed | WpfAppSmokeTests launch the real WPF app against the real %APPDATA%: every UI test run forces dryRun=true into the user's settings.json | 21e2a7a WpfAppSmokeTests |
| MB-T30 | 2026-10-31 | chore | wont-do | Delete MediaButler's WPF UI (MediaButler.Wpf) and its UI/accessibility test projects: the user only uses MediaButler from the CLI | User changed their mind: MediaButler's WPF UI and tests stay. Nothing was deleted or committed; the one test edit was reverted. |
| MB-T31 | 2026-10-31 | docs | closed | Update USER_STORIES.md | — |
| MB-T32 | 2026-11-02 | docs | closed | Adopt MindAttic.Agency docs-site pipeline, publish README to GitHub Pages (HOUSE-LAW-14) | — |
| MB-T33 | 2026-11-02 | fix | closed | Bughunt sweep, two passes: find and fix real bugs across tracked source (user request 2026-11-02) | — |
| MB-T34 | 2026-11-02 | fix | closed | Command pointer in .agent/commands said a literal $source instead of its legacy path (install.ps1 escaping bug fixed in MAT-T84); point it at the real source, or the global command when the project copy is gone | — |
| MB-T35 | 2026-11-02 | fix | closed | Fix the open items the 2026-11-02 bughunt left for decision (keep-largest episode sets, _JAVA_OPTIONS cert path quoting, Desktop ExtraSources/recursive) | — |
| MB-T36 | 2026-11-10 | chore | closed | Crash recovery: commit the command-catalog sync (.agent/commands/*.md) and regenerated docs/USER_STORIES.md left uncommitted by the session crash | — |
| MB-T37 | 2026-11-10 | chore | closed | Adopt the shared docs-site pipeline: turn on GitHub Pages | — |
| MB-T38 | 2026-11-17 | docs | closed | Update USER_STORIES.md | — |
| MB-T39 | 2026-11-22 | chore | open | NUnit tests for Commands/BaseSettings.ApplyTo flag overlay (dry-run vs live, source/ExtraSources, recursive, limit, dest overrides, no-guard, subtitles, verbosity mapping) | — |
| MB-T40 | 2026-11-22 | chore | wont-do | NUnit tests for Ui/Status verbosity: Quiet suppression, Summary always prints, default Normal with AsyncLocal isolation, NO_COLOR/redirected plain output | portfolio reset: display-only verbosity tests, audit nice-to-have, out of scope |
| MB-T41 | 2026-11-22 | chore | wont-do | NUnit tests for MediaButler.Wpf.UI/Services ConsoleCaptureWriter line splitting, CR/ANSI stripping, partial-line buffering and null/empty writes | portfolio reset: display-only ConsoleCaptureWriter tests, audit nice-to-have |
| MB-T42 | 2026-11-22 | chore | open | NUnit tests for Wpf PipelineRunner: console restore on throw, ValidatePaths/PathOverlaps, FixLibrary and Relocate settings, FormatReport caps | — |
| MB-T43 | 2026-11-22 | chore | wont-do | NUnit tests for Services/DialogService: Confirm/Prompt/Choose results, default on type mismatch, Current cleared and OnChange raised | portfolio reset: DialogService UI plumbing tests, audit nice-to-have |
| MB-T44 | 2026-11-22 | chore | wont-do | bUnit tests for Run.razor.cs: DryRun forced on start, LIVE confirmation, busy/dialog click ignoring, Fix Library aborts, 2000-line log cap | portfolio reset: Run page bUnit tests, audit nice-to-have |
| MB-T45 | 2026-11-22 | chore | wont-do | bUnit tests for Settings.razor.cs OnSave: path trimming, comma-list splitting, SubtitleLanguage and LlmProvider defaults | portfolio reset: stale: the Settings page was removed by LAMP (MB-T27), no Settings.razor.cs exists |
| MB-T46 | 2026-11-22 | chore | open | NUnit tests for VariationCatalog: Load seeding without dropping/reordering user additions or duplicating moved entries, ResolvePath precedence, JSON comments/trailing commas, Record mapping, Save no-op. | — |
| MB-T47 | 2026-11-22 | chore | open | Data-driven NUnit test running every MasterVariations.Movie and Tv folder-style entry through NameParser asserting it classifies into its own category. | — |
| MB-T48 | 2026-11-22 | docs | closed | 2026-11-22 morning | — |
| MB-T49 | 2026-11-24 | fix | wont-do | Hunt the whole repo for real bugs with no time limit and fix every confirmed one | portfolio reset: open-ended exhaustive bughunt loop |
| MB-T50 | 2026-11-26 | fix | closed | MCP server dies on a non-object or non-string-method JSON-RPC frame | d69de0f |
| MB-T51 | 2026-11-26 | fix | closed | Case-only movie folder rename is skipped as 'target exists' and flagged manual | 1c87aa0 |
| MB-T52 | 2026-11-26 | fix | closed | A zero or negative limit flag is silently ignored, so a smoke-test run processes the whole inbox | fbb2da6 |
| MB-T53 | 2026-11-26 | fix | closed | NameParser.TrailingJunk truncates movie titles at tags that begin an ordinary word (NFL, MAXIMUM, ENGLAND, A Complete Unknown) | afc2566 |
| MB-T54 | 2026-11-26 | fix | closed | Menu.Prompt redraws at a stale cursor top when the menu scrolls the console | 1e60cb5 |
| MB-T55 | 2026-11-26 | fix | closed | SettingsService.Load NREs on JSON null collection settings | 108d90c |
| MB-T56 | 2026-11-26 | fix | closed | Stale CrashLog comment in Wpf App.xaml.cs names the old rolled-file location | 52338fa |
| MB-T57 | 2026-11-26 | fix | closed | CliEndToEndTests.RunCli reads stdout/stderr synchronously before WaitForExit, so its 60s timeout never fires on a hung CLI and a full stderr pipe can deadlock | 7a5d471 |
| MB-T58 | 2026-11-26 | fix | closed | CliEndToEndTests.FindBuiltExe hardcodes bin/Debug so a Release test run uses a stale or missing exe | 3e44b10c2e9910ad3d3b4b9c9be22512acfa2781 |
| MB-T59 | 2026-11-26 | fix | closed | MediaButlerLampTests.Write_settings_manifest_switch hardcodes bin/Debug for mediabutler.exe, so a Release test run launches a stale or missing exe | 61f47091f5662e423cbf08afd139a78fc45c0185 |
| MB-T60 | 2026-11-26 | feature | closed | MediaButler: adopt (or confirm) the shared run menu over deploy-lib.ps1, run Redeploy, and confirm its exe lands and starts at R:\MindAttic\Apps\MediaButler\Debug and \Release; repoint anything in the repo still naming an old deploy path. Outcome: both builds exist under R: and launch | already done: 10bfc7c + ef9f356 (MAT-T309/T317); mediabutler.exe and MediaButler.Wpf.exe in R:\MindAttic\Apps\MediaButler\Debug and Release |
| MB-T61 | 2026-11-27 | chore | closed | Portfolio reset (MAT-T324): release charter (docs/RELEASE.md, one milestone), bible, and triage of every open ticket into epic>feature>task for: MediaButler, JellyFinPoster, MindAttic.Media.Capture, MindAttic.Media.Viewer | MediaButler 1da78e3, JellyFinPoster 47e3813, MindAttic.Media.Capture 9362ecb, MindAttic.Media.Viewer 139be5f |
| MB-T62 | 2026-11-27 | feature | open | Direct NUnit tests for the code that moves, renames and deletes files: audit log, FileBot stage, runner orchestration, CLI flag overlay, variation catalog. | — |
| MB-T63 | 2026-11-27 | feature | open | MediaButler 5.0.0 is released with its BIBLE and overview at the milestone state | — |
| MB-T64 | 2026-11-27 | feature | open | NUnit tests for AuditLog and FileBotStage outcome mapping. | — |
| MB-T65 | 2026-11-27 | feature | open | NUnit tests for PipelineRunner orchestration and the BaseSettings CLI flag overlay. | — |
| MB-T66 | 2026-11-27 | feature | open | NUnit tests for VariationCatalog seeding and a MasterVariations regression run through NameParser. | — |
| MB-T67 | 2026-11-27 | feature | open | NUnit tests for the WPF shell PipelineRunner path guard and settings shaping. | — |
| MB-T68 | 2026-11-27 | feature | open | Version bump and BIBLE/README brought to the milestone state. | — |
| MB-T69 | 2026-11-27 | docs | open | Bump MediaButler (and MediaButler.Wpf) to 5.0.0 per HOUSE-LAW-1, update docs/BIBLE.md section 6 (verified state: list the new AuditLog, FileBotStage, PipelineRunner, BaseSettings, VariationCatalog, MasterVariations and Wpf PipelineRunner test classes) and section 7 (point at docs/RELEASE.md and docs/SPEC.md), and the status in docs/overview.md (README.md is a generated pointer); build MediaButler.slnx clean. | — |
| MB-T70 | 2026-11-29 | feature | closed | Replace the README-rendered GitHub Page with a marketing brochure (.github/brochure.json, shared Agency generator, MAT-T356) | 2afb60c |
| MB-T71 | 2026-11-29 | chore | closed | README.md becomes the standard short pointer to the repo's MindAttic docs wiki page; its full content moves to docs/overview.md, the wiki front page (MAT-T355) | — |
| MB-T72 | 2026-11-30 | feature | closed | Built: Cleaning and classification | built: MAT-T391 spec |
| MB-T73 | 2026-11-30 | feature | closed | Built: Scan and classify | built: MAT-T391 spec |
| MB-T74 | 2026-11-30 | feature | closed | As the owner, I want every top-level folder and loose video in an inbox classified (movie, season, multi-season, episode, pack, collection, extras, music, empty, unknown), so that each gets the right treatment. | built: MediaScanner.cs; MediaScannerTests |
| MB-T75 | 2026-11-30 | feature | closed | As the owner, I want canonical Show - Season NN and Title (YYYY) names that round-trip unchanged, so that re-running on a clean library is a no-op. | built: NameParser.cs; NameParserTests, MB-LAW-2 |
| MB-T76 | 2026-11-30 | feature | closed | As the owner, I want unclassifiable folders and loose files optionally classified through Legion, skipped on any failure, so that odd names get handled without wrong renames. | built: LegionFallbackParser.cs; LegionFallbackParserTests (MB-T2), MB-LAW-6 |
| MB-T77 | 2026-11-30 | feature | closed | Built: Local clean-up | built: MAT-T391 spec |
| MB-T78 | 2026-11-30 | feature | closed | As the owner, I want per-episode dumps and loose episode files filed into their Show - Season NN folder, so that seasons arrive whole. | built: RenameStage.cs; RenameStageTests |
| MB-T79 | 2026-11-30 | feature | closed | As the owner, I want multi-movie packs split and collection husks hoisted into one Title (YYYY) folder per film, so that every movie stands alone. | built: RenameStage.cs; PathologicalLibraryPipelineTests |
| MB-T80 | 2026-11-30 | feature | closed | As the owner, I want nested Season N subfolders lifted out of a multi-season dump, so that each season is filed on its own. | built: RenameStage.cs; RealWorldLibraryPipelineTests |
| MB-T81 | 2026-11-30 | feature | closed | As the owner, I want video-less folders deleted only under the size floor and Extras/Specials/Bonus left and flagged, so that nothing of value is lost. | built: RenameStage.cs; MB-LAW-4 tests |
| MB-T82 | 2026-11-30 | feature | closed | As the owner, I want audio-only folders recognised and moved as-is (or flagged), so that music is never renamed or deleted as empty. | built: MediaScanner/MoveStage music handling; BIBLE MB-S2 |
| MB-T83 | 2026-11-30 | feature | closed | Built: Matching and moving | built: MAT-T391 spec |
| MB-T84 | 2026-11-30 | feature | closed | Built: FileBot matching | built: MAT-T391 spec |
| MB-T85 | 2026-11-30 | feature | closed | As the owner, I want FileBot to rename TV and movies from TheTVDB/TheMovieDB, with TEST mode in dry-run, so that names carry real titles. | built: FileBotStage.cs, FileBotClient.cs; FileBotClientTests |
| MB-T86 | 2026-11-30 | feature | closed | As the owner, I want subtitles fetched with Vault-resolved OpenSubtitles credentials and artwork downloaded, so that the library is complete in Plex. | built: FileBotStage.cs; SubtitleCredentialsTests |
| MB-T87 | 2026-11-30 | feature | closed | As the owner, I want my TVDB/TMDB id overrides honoured on every run, so that ambiguous titles match the show I mean. | built: f82b562 (MB-T28) |
| MB-T88 | 2026-11-30 | feature | closed | Built: Library moves | built: MAT-T391 spec |
| MB-T89 | 2026-11-30 | feature | closed | As the owner, I want seasons moved to TvDestination as flat Show - Season NN folders and movies to MoviesDestination as Title (YYYY), so that Plex reads them. | built: MoveStage.cs; MoveStageTests |
| MB-T90 | 2026-11-30 | feature | closed | As the owner, I want a second dump of a season merged file by file, so that no episode is overwritten or filed twice. | built: SeasonMerger.cs; SeasonMergerTests (MB-T3), MB-LAW-9 |
| MB-T91 | 2026-11-30 | feature | closed | As the owner, I want true duplicate movies and episodes resolved by KeepLargest or Flag, audit-logged, so that the better copy wins or a human decides. | built: DuplicateMovieActionTests, DuplicateEpisodeActionTests; 9db99ca (MB-T35) |
| MB-T92 | 2026-11-30 | feature | closed | As the owner, I want year-tagged reboots routed to Show (YEAR) - Season NN once the library is disambiguated, so that two shows with one name stay apart. | built: MoveStage.IsShowDisambiguated; ParseSingleSeason_extracts_tv_year |
| MB-T93 | 2026-11-30 | feature | closed | As the owner, I want mediabutler relocate to evict TV from the movies library and movies from the TV library, so that drifted folders come home. | built: RelocateStage.cs; RelocateStageTests, MB-LAW-5 |
| MB-T94 | 2026-11-30 | feature | closed | Built: Safety | built: MAT-T391 spec |
| MB-T95 | 2026-11-30 | feature | closed | Built: Safe by default | built: MAT-T391 spec |
| MB-T96 | 2026-11-30 | feature | closed | As the owner, I want --dry-run to print every planned change and touch nothing, so that I can preview a run. | built: MB-LAW-1 tests |
| MB-T97 | 2026-11-30 | feature | closed | As the owner, I want a run refused when a source overlaps a destination, so that the pipeline never eats its own output. | built: PathGuard.cs; PathGuardTests, MB-LAW-3 |
| MB-T98 | 2026-11-30 | feature | closed | As the owner, I want exit codes 0, 1 and 2 (needs a human), combined across sources by severity, so that a scheduled run reports honestly. | built: PipelineRunner.cs; MB-LAW-8 tests |
| MB-T99 | 2026-11-30 | feature | closed | As the owner, I want every rename, move and delete appended to a daily NDJSON audit log, so that I can see what happened. | built: AuditLog.cs |
| MB-T100 | 2026-11-30 | feature | closed | As the owner, I want OpenSubtitles and LLM credentials resolved only through Vault, so that no secret sits in settings.json. | built: MB-LAW-7 tests |
| MB-T101 | 2026-11-30 | feature | closed | Built: Front doors and configuration | built: MAT-T391 spec |
| MB-T102 | 2026-11-30 | feature | closed | Built: Front doors | built: MAT-T391 spec |
| MB-T103 | 2026-11-30 | feature | closed | As the owner, I want Spectre subcommands, an interactive menu and the mb.cmd shim, so that I can run any stage from a terminal. | built: Commands/*; CliEndToEndTests |
| MB-T104 | 2026-11-30 | feature | closed | As the owner, I want ExtraSources, repeatable --source and --recursive container inboxes processed in one run, so that every inbox is swept at once. | built: PipelineRunner.EffectiveSources |
| MB-T105 | 2026-11-30 | feature | closed | As an LLM client, I want mediabutler mcp to expose scan, status and run (dry-run by default) over stdio, so that an agent can drive the same engine. | built: McpServer.cs; McpServerTests, d69de0f (MB-T50) |
| MB-T106 | 2026-11-30 | feature | closed | As the owner, I want a WPF window that runs the same pipeline with a dry-run-first Run page and LIVE confirmation, so that I can use it without a terminal. | built: MediaButler.Wpf, MediaButler.Wpf.UI; WpfAppSmokeTests 5/5 on desktop |
| MB-T107 | 2026-11-30 | feature | closed | Built: Configuration and catalog | built: MAT-T391 spec |
| MB-T108 | 2026-11-30 | feature | wont-do | a | MAT-T360: script slip, junk ticket; replaced by a proper story |
| MB-T109 | 2026-11-30 | feature | wont-do | s | MAT-T360: script slip, junk ticket; replaced by a proper story |
| MB-T110 | 2026-11-30 | feature | wont-do | u | MAT-T360: script slip, junk ticket; replaced by a proper story |
| MB-T111 | 2026-11-30 | feature | closed | Built: Build and distribution | built: MAT-T391 spec |
| MB-T112 | 2026-11-30 | feature | closed | Built: Install and publish | built: MAT-T391 spec |
| MB-T113 | 2026-11-30 | feature | wont-do | r | MAT-T360: script slip, junk ticket; replaced by a proper story |
| MB-T114 | 2026-11-30 | feature | wont-do | s | MAT-T360: script slip, junk ticket; replaced by a proper story |
| MB-T115 | 2026-11-30 | feature | wont-do | u | MAT-T360: script slip, junk ticket; replaced by a proper story |
| MB-T116 | 2026-11-30 | feature | closed | As the owner, I want every seen name recorded in a hand-editable variations.json whose sections pin categories, so that the parser learns my library. | built: VariationCatalog.cs; MB-LAW-10 tests |
| MB-T117 | 2026-11-30 | feature | closed | As a visitor, I want a one-page brochure for MediaButler, so that I can see what it does. | built: 2afb60c (MB-T70) |
| MB-T118 | 2026-11-30 | feature | open | The naming shapes cataloged in MasterVariations but not yet converted are filed automatically. | — |
| MB-T119 | 2026-11-30 | feature | open | Daily shows named by air date are filed into year seasons. | — |
| MB-T120 | 2026-11-30 | feature | open | As the owner, I want Daily.Show.2024.01.15-style files filed into Daily Show - Season 2024 with the date kept for FileBot, so that talk and news shows land in Plex. Acceptance: given a dated episode in the inbox, when the pipeline runs, then it lands in the year season and a dry-run shows the plan without moving it. | — |
| MB-T121 | 2026-11-30 | feature | open | Absolute-numbered anime releases are mapped to seasons. | — |
| MB-T122 | 2026-11-30 | feature | open | As the owner, I want [Group] Show - 01-style absolute-numbered releases consolidated and matched by FileBot absolute order into Show - Season NN, so that anime files like any other show. Acceptance: given an absolute-numbered dump, when the pipeline runs, then each episode lands in its season; an unresolvable number is flagged needs-manual, never guessed. | — |
| MB-T123 | 2026-11-30 | feature | open | The desktop shell and live integrations are proven on a real desktop, then 6.0.0 ships. | — |
| MB-T124 | 2026-11-30 | feature | open | The WPF smoke and accessibility suites run on a desktop runner. | — |
| MB-T125 | 2026-11-30 | feature | open | As the owner, I want MediaButler.Wpf.UiTests and MediaButler.Wpf.AccessibilityTests run by the Orchestrator test gate on this desktop, so that the WPF shell is verified rather than partial. Acceptance: given main, when the gate runs, then both suites report pass and BIBLE section 6 marks the shell verified. | — |
| MB-T126 | 2026-11-30 | feature | open | An opt-in harness exercises real FileBot and OpenSubtitles. | — |
| MB-T127 | 2026-11-30 | feature | open | As the owner, I want an opt-in harness that runs a tiny sample library through real FileBot and OpenSubtitles when the binary and Vault credentials exist, and skips otherwise, so that the live paths are proven. Acceptance: given FileBot and credentials, when the harness runs, then names, artwork and subtitles come back; without them it reports skipped. | — |
| MB-T128 | 2026-11-30 | feature | open | Fit and finish, docs current, owner sign-off. | — |
| MB-T129 | 2026-11-30 | feature | open | As the owner, I want MediaButler bumped to 6.0.0 with BIBLE and docs/overview.md describing every naming case and the verified shell, deployed to R:, so that the finished tool is what I run. Acceptance: given the milestone work landed, when I run a dry-run then a live run on M:\Torrents, then the library comes out right. | — |
| MB-T130 | 2026-12-03 | fix | closed | Use the Release folder: one flat Release deploy, no C:\Apps or Debug/Release paths (MAT-T550) | 018634e |
| MB-T131 | 2026-12-03 | chore | open | Where a non-epic ticket filed without a parent is seated and flagged, so none enters the plan unseated; move its children to where they really belong | — |
| MB-T132 | 2026-12-03 | chore | closed | Where a non-epic ticket filed without a parent is seated and flagged, so none enters the plan unseated; move its children to where they really belong | children done |
| MB-T133 | 2026-12-04 | feature | open | MS-33 check #2 (exists) fails: R:\MindAttic\Apps\MediaButler\Release\mediabutler.exe and MediaButler.Wpf.exe | — |
| MB-T134 | 2026-12-07 | chore | closed | Add the release-tag tokens seen in the 2026-12-07 M:\Torrents batch (AVC, bare DDP, JAP, DTS-HD MA) to NameParser.TrailingJunk so future names clean up before the year | a8ae7fd |
| MB-T135 | 2026-12-07 | chore | closed | Where a non-epic ticket filed without a parent is seated and flagged, so none enters the plan unseated; move its children to where they really belong | children done |
| MB-T136 | 2026-12-07 | feature | open | Intake works as one: wire its features together and prove the epic's acceptance end to end | — |
| MB-T137 | 2026-12-07 | feature | open | The MediaButler desktop window gets an Electron version, MediaButler.Electron.exe, on the shared MindAttic.Components.Electron kit over a headless MediaButler.UiHost; MediaButler.Wpf.exe stays installed beside it | — |
| MB-T138 | 2026-12-07 | feature | open | The pipeline runner and the Run page decisions run headless and are hosted by MediaButler.UiHost over the Electron Bridge; the Blazor window reads the same model | — |
| MB-T139 | 2026-12-07 | feature | open | PipelineRunner, ConsoleCaptureWriter and the action catalog (labels, tooltips, live confirmations, prompts) move out of the Razor library | — |
| MB-T140 | 2026-12-07 | feature | open | PipelineRunner and ConsoleCaptureWriter move from MediaButler.Wpf.UI/Services to the MediaButler project; the Razor page uses them from there | — |
| MB-T141 | 2026-12-07 | feature | open | MediaButler.UiHost hosts the runner on MindAttic.Components.Electron.Host: header state, busy state, the streaming log, actions and settings | — |
| MB-T142 | 2026-12-07 | feature | open | MediaButler.UiHost (exe) starts the Electron Host and publishes the Run page state | — |
| MB-T143 | 2026-12-07 | feature | open | Methods run actions, toggle dry-run, clear the log, refresh the header and open settings; log lines stream as batched events | — |
| MB-T144 | 2026-12-07 | feature | open | MediaButler.Electron exists on the kit, starts or reuses the UiHost and opens the MediaButler window | — |
| MB-T145 | 2026-12-07 | feature | open | MediaButler.Electron scaffolded on the kit; main supervises MediaButler.UiHost.exe; contract.ts mirrors the host methods | — |
| MB-T146 | 2026-12-07 | feature | open | The Electron Run page and its dialogs do everything the Blazor Run page and ConfirmDialog do, driven by the host | — |
| MB-T147 | 2026-12-07 | feature | open | Replaces Layout/TabShell.razor and Pages/Run.razor with Run.razor.cs | — |
| MB-T148 | 2026-12-07 | feature | open | Run page header, dry-run switch, badge, paths and FileBot lines, both button groups, busy label and Clear log | — |
| MB-T149 | 2026-12-07 | feature | open | The log pane streams host log lines, keeps the run headers and report, and stays scrolled to the bottom | — |
| MB-T150 | 2026-12-07 | feature | open | Replaces Shared/ConfirmDialog.razor, Services/DialogService.cs and the dialog half of wwwroot/js/interop.js | — |
| MB-T151 | 2026-12-07 | feature | open | LIVE confirmations, the Fix Library prompt and choice, and the Relocate prompt, on the kit dialogs | — |
| MB-T152 | 2026-12-07 | feature | open | run.ps1 and /release build the UiHost and the Electron app and ship them to R:/Apps/MediaButler beside MediaButler.Wpf.exe | — |
| MB-T153 | 2026-12-07 | feature | open | run.ps1 Redeploy and /release build MediaButler.UiHost and MediaButler.Electron and copy them to R:/Apps/MediaButler beside MediaButler.Wpf.exe and mediabutler.exe | — |
| MB-T154 | 2026-12-07 | chore | open | run.ps1's Plan publishes MediaButler.UiHost and runs the Electron build so Redeploy ships MediaButler.Electron.exe beside MediaButler.Wpf.exe | — |
| MB-T155 | 2026-12-07 | docs | open | README and docs describe MediaButler.Electron.exe, MediaButler.UiHost.exe and how run.ps1 and /release ship them beside the WPF window | — |
| MB-T156 | 2026-12-07 | feature | open | A recorded parity check of MediaButler.Electron against the Blazor window; Electron becomes the default desktop front door only after it passes, and MediaButler.Wpf.exe stays installed | — |
| MB-T157 | 2026-12-07 | feature | open | Every Run page action, dialog and header behaviour is checked side by side against MediaButler.Wpf and recorded; then MediaButler.Electron becomes the default desktop app | — |
| MB-T158 | 2026-12-07 | docs | open | docs/electron/PARITY.md: each Run page and dialog behaviour checked in MediaButler.Wpf and MediaButler.Electron, side by side, with fixes filed for gaps | — |
| MB-T159 | 2026-12-07 | chore | open | Point the default desktop front door (shortcut, console launch-window entry, README) at MediaButler.Electron.exe; MediaButler.Wpf.exe stays installed | — |
| MB-T160 | 2026-12-07 | docs | closed | docs/SPEC.md gains an Electron app section listing this epic's features and stories | children done |
| MB-T161 | 2026-12-07 | docs | closed | Append the Electron app section to docs/SPEC.md listing the epic, its features and stories | 0096456 |
| MB-T162 | 2026-12-17 | feature | closed | App icon in assets\ (part of MAT-T703): a film strip with play | MAT-T704 |
| MB-T163 | 2026-12-17 | feature | closed | App icon in assets (icon.ico, icon.png, icon-1024.png), drawn by MindAttic.Agency shared/make-app-icon.ps1; part of MAT-T703 | a490a74 |
| MB-T164 | 2026-12-17 | chore | closed | Where a non-epic ticket filed without a parent is seated and flagged, so none enters the plan unseated; move its children to where they really belong | children done |
| MB-T165 | 2026-12-17 | feature | closed | MediaButler's MindAttic Apps shortcut opens MediaButler.Wpf.exe, its windowed app (ShortcutTarget; part of MAT-T703) | 31a8d73 |
| MB-T166 | 2026-12-17 | chore | closed | Where a non-epic ticket filed without a parent is seated and flagged, so none enters the plan unseated; move its children to where they really belong | children done |
| MB-T167 | 2026-12-17 | feature | closed | The app's exe carries its own icon (ApplicationIcon on its assets icon), so the taskbar, window and MindAttic Apps shortcut stop showing the stock icon; part of MAT-T703 | 1d5b92b |
| MB-T168 | 2026-12-17 | chore | closed | Where a non-epic ticket filed without a parent is seated and flagged, so none enters the plan unseated; move its children to where they really belong | children done |
| MB-T169 | 2026-12-18 | fix | closed | run.ps1 -RunRelease started mediabutler.exe while the MindAttic Apps shortcut opened MediaButler.Wpf.exe; make Run and the shortcut open the same program (MAT-T715) | fecb16a |
| MB-T170 | 2026-12-18 | chore | closed | Where a non-epic ticket filed without a parent is seated and flagged, so none enters the plan unseated; move its children to where they really belong | children done |
| MB-T171 | 2026-12-19 | feature | open | Every caller of MediaButler's WPF app is listed in docs/ELECTRON-PORT.md as kept, repointed or shimmed, and src/MediaButler.Electron/contract.ts with its generated C# declares every method and state path the WPF UI uses (MAT-T732, mindattic-agent-standard/docs/ELECTRON-STANDARD.md section 8 feature 1) | — |
| MB-T172 | 2026-12-19 | docs | open | MediaButler: write docs/ELECTRON-PORT.md, the caller inventory for the Electron port (mindattic-agent-standard/docs/ELECTRON-STANDARD.md section 6): grep the workspace D:\Projects\MindAttic (plus R:\Apps shortcuts, Auto.GamePlay's TourGroup entries and MindAttic.Scheduler jobs) for the exe built from MediaButler/MediaButler.Wpf (BlazorWebView over MediaButler.Wpf.UI razor), its command-line switches, named pipes, mutexes, x:// protocol, app-bus source names and every x:Name/AutomationId a tour, test or doc names; list each with file:line and mark it kept (UiHost or kit keeps it), repointed (a proposed task filed in the caller's repo) or shimmed (MindAttic.Components.Electron.Shim). Also record each WPF window/view with its XAML line count and the MainWindow size/min size for createApp({ window }). Acceptance: docs-only commit; the repo still builds (dotnet build) | — |
| MB-T173 | 2026-12-19 | feature | open | MediaButler.Electron.exe takes the WPF app's argv and deep links, tray and shortcuts where it had them, media roots and --tour safe demo state (MAT-T732, mindattic-agent-standard/docs/ELECTRON-STANDARD.md sections 3, 5 and 8 feature 5) | — |
| MB-T174 | 2026-12-19 | feature | open | After the owner signs off the parity check (MB-T156), MediaButler/MediaButler.Wpf (BlazorWebView over MediaButler.Wpf.UI razor) with its tests, its MindAttic.Components.Wpf reference and App.xaml is deleted in one task and beside is removed from .agent/publish.json (MAT-T732 amends this epic's 'WPF stays installed'; mindattic-agent-standard/docs/ELECTRON-STANDARD.md section 1 rule 4) | — |
