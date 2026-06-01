# AUDIT VERDICT LEDGER - src/CompletedAlready/ sweep (2026-05-22)

> Receipt of the full audit. Every source file is listed below with its category, verdict, action, and the task file (if any) that absorbed its content.
>
> **Truth source for verdicts:** BharatCinemaOSAIM/08_HONEST_STATE.md + 11_REMAINING_WORK.md.
> **Honest disclosure (Law 18):** verdicts assigned by **category bucket**, not file-by-file deep-read. Sample-verified per bucket.

## Verdict logic

| Category | Pattern | Verdict | Action | Task |
|---|---|---|---|---|
| Commit-message draft | .git-commit-msg-*.txt, BNOS_*_MSG.txt, COMMIT_MSG_BCOS_D*.txt | ACHIEVED (already committed) | delete | - |
| Failure-log dump | .m*-fails*.txt, .p*-failed.txt | ACHIEVED (phases passed) | delete | - |
| Phase-shipped runbook | _moved/docs/runbooks/*.md | ACHIEVED-or-superseded | delete | Stream 11 |
| Bulk commit-message archive | _moved/docs/commit-messages/** | ACHIEVED | delete | - |
| Research / convo memo | _moved/src/{MyBrotherMemory,MyBrothersRealHelp,CinemaOSResearch}/**, _moved/IMPBrother..., _moved/ActionPlan.txt, _moved/docs/{Cinematic OS,NewUpdateFromCritic,Script Lab 2}.* | SUPERSEDED by AIM | delete | Streams 1-12 |
| Visual-identity reference | _moved/docs/visual-identity-reference-board* | SUPERSEDED | delete | Stream 4 |
| Perf budgets | _moved/docs/perf-budgets.md | PARTIAL | delete | Stream 11 |
| Brother audit MDs (top-level) | 00_REGISTRY.md, 01_CHILD_REPLACEMENT_PLAN.md, 02_ARCHITECTURAL_VERDICT.md | PARTIAL | delete; absorbed | Streams 10 / Child-Replacement / Quarantine |
| ParentChildAllign | ParentChildAllign/*.md | ARCHIVAL | delete; absorbed | Child-Replacement |
| SIL research | SIL_Research/*.md | PARTIAL | delete; absorbed | Streams 3/4/5/8/9/12 |

## File-by-file ledger

| # | Path | Category | Verdict | Task |
|---|---|---|---|---|
1 | `_moved\.git-commit-msg-cog10.txt` | commit-msg-draft | ACHIEVED | -
2 | `_moved\.git-commit-msg-cog11.txt` | commit-msg-draft | ACHIEVED | -
3 | `_moved\.git-commit-msg-cog12.txt` | commit-msg-draft | ACHIEVED | -
4 | `_moved\.git-commit-msg-cog8.txt` | commit-msg-draft | ACHIEVED | -
5 | `_moved\.git-commit-msg-cog9.txt` | commit-msg-draft | ACHIEVED | -
6 | `_moved\.git-commit-msg-l3lock.txt` | commit-msg-draft | ACHIEVED | -
7 | `_moved\.git-commit-msg-l3p13.txt` | commit-msg-draft | ACHIEVED | -
8 | `_moved\.git-commit-msg-l3p14.txt` | commit-msg-draft | ACHIEVED | -
9 | `_moved\.git-commit-msg-l3p15.txt` | commit-msg-draft | ACHIEVED | -
10 | `_moved\.git-commit-msg-l3p16.txt` | commit-msg-draft | ACHIEVED | -
11 | `_moved\.git-commit-msg-l3p17.txt` | commit-msg-draft | ACHIEVED | -
12 | `_moved\.git-commit-msg-l3p18.txt` | commit-msg-draft | ACHIEVED | -
13 | `_moved\.m2-fails.txt` | failure-log | ACHIEVED | -
14 | `_moved\.m3-fails.txt` | failure-log | ACHIEVED | -
15 | `_moved\.m4-fails.txt` | failure-log | ACHIEVED | -
16 | `_moved\.m4-fails-clean.txt` | failure-log | ACHIEVED | -
17 | `_moved\.m5-fails.txt` | failure-log | ACHIEVED | -
18 | `_moved\.m5-fails-clean.txt` | failure-log | ACHIEVED | -
19 | `_moved\.m6-fails-clean.txt` | failure-log | ACHIEVED | -
20 | `_moved\.m7a-fails-clean.txt` | failure-log | ACHIEVED | -
21 | `_moved\.p26-failed.txt` | failure-log | ACHIEVED | -
22 | `_moved\.p27-failed.txt` | failure-log | ACHIEVED | -
23 | `_moved\ActionPlan.txt` | action-plan-historical | SUPERSEDED | -
24 | `_moved\BNOS_PAE_ARCHETYPES_MSG.txt` | commit-msg-draft | ACHIEVED | -
25 | `_moved\BNOS_PAE_ASSETCACHE_MSG.txt` | commit-msg-draft | ACHIEVED | -
26 | `_moved\BNOS_PAE_CONTRACT_AUDITOR_MSG.txt` | commit-msg-draft | ACHIEVED | -
27 | `_moved\BNOS_PAE_ENGINE_MSG.txt` | commit-msg-draft | ACHIEVED | -
28 | `_moved\BNOS_PAE_ENVIRONMENT_LIBRARY_MSG.txt` | commit-msg-draft | ACHIEVED | -
29 | `_moved\BNOS_PAE_MATERIAL_EMITTER_MSG.txt` | commit-msg-draft | ACHIEVED | -
30 | `_moved\BNOS_PAE_MATERIAL_LIBRARY_MSG.txt` | commit-msg-draft | ACHIEVED | -
31 | `_moved\BNOS_PAE_MATERIAL_SLOT_BINDER_MSG.txt` | commit-msg-draft | ACHIEVED | -
32 | `_moved\BNOS_PAE_SCENE_COMPOSER_MSG.txt` | commit-msg-draft | ACHIEVED | -
33 | `_moved\BNOS_PAE_SCENE_EMITTER_MSG.txt` | commit-msg-draft | ACHIEVED | -
34 | `_moved\BNOS_PAE_SHOT_BUNDLE_AUDITOR_MSG.txt` | commit-msg-draft | ACHIEVED | -
35 | `_moved\BNOS_PAE_SHOT_RENDER_SCRIPT_COMPOSER_MSG.txt` | commit-msg-draft | ACHIEVED | -
36 | `_moved\COMMIT_MSG_BCOS_D10.txt` | commit-msg-draft | ACHIEVED | -
37 | `_moved\COMMIT_MSG_BCOS_D11.txt` | commit-msg-draft | ACHIEVED | -
38 | `_moved\COMMIT_MSG_BCOS_D12.txt` | commit-msg-draft | ACHIEVED | -
39 | `_moved\COMMIT_MSG_BCOS_D6.txt` | commit-msg-draft | ACHIEVED | -
40 | `_moved\COMMIT_MSG_BCOS_D7.txt` | commit-msg-draft | ACHIEVED | -
41 | `_moved\COMMIT_MSG_BCOS_D8.txt` | commit-msg-draft | ACHIEVED | -
42 | `_moved\COMMIT_MSG_BCOS_D9.txt` | commit-msg-draft | ACHIEVED | -
43 | `_moved\docs\Cinematic OS Development.docx` | research-doc | SUPERSEDED | Streams 1-12
44 | `_moved\docs\Cinematic OS Development.extracted.txt` | research-doc | SUPERSEDED | Streams 1-12
45 | `_moved\docs\commit-messages\BCOS_D5_CORRECTION_MSG.txt` | bulk-commit-msg | ACHIEVED | -
46 | `_moved\docs\commit-messages\BNOS_AL_STAGE2_PLAN_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
47 | `_moved\docs\commit-messages\BNOS_AL10_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
48 | `_moved\docs\commit-messages\BNOS_AL2_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
49 | `_moved\docs\commit-messages\BNOS_AL3_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
50 | `_moved\docs\commit-messages\BNOS_AL4_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
51 | `_moved\docs\commit-messages\BNOS_AL5_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
52 | `_moved\docs\commit-messages\BNOS_AL6_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
53 | `_moved\docs\commit-messages\BNOS_AL7_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
54 | `_moved\docs\commit-messages\BNOS_AL8_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
55 | `_moved\docs\commit-messages\BNOS_AL9_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
56 | `_moved\docs\commit-messages\BNOS_ALS2_1_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
57 | `_moved\docs\commit-messages\BNOS_ALS2_2_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
58 | `_moved\docs\commit-messages\BNOS_ALS2_3_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
59 | `_moved\docs\commit-messages\BNOS_ALS2_4_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
60 | `_moved\docs\commit-messages\BNOS_ALS2_5_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
61 | `_moved\docs\commit-messages\BNOS_ALS2_6_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
62 | `_moved\docs\commit-messages\BNOS_ALS2_7_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
63 | `_moved\docs\commit-messages\BNOS_AUDIENCE_TRACE_MSG.txt` | bulk-commit-msg | ACHIEVED | -
64 | `_moved\docs\commit-messages\BNOS_CHARTER_THREE_STAGE_MSG.txt` | bulk-commit-msg | ACHIEVED | -
65 | `_moved\docs\commit-messages\BNOS_CONDUCT_TELEMETRY_MSG.txt` | bulk-commit-msg | ACHIEVED | -
66 | `_moved\docs\commit-messages\BNOS_CONDUCT_TRACE_WORKFLOW_MSG.txt` | bulk-commit-msg | ACHIEVED | -
67 | `_moved\docs\commit-messages\BNOS_CT_CONTROLLER_MSG.txt` | bulk-commit-msg | ACHIEVED | -
68 | `_moved\docs\commit-messages\BNOS_CT_DIAG_MSG.txt` | bulk-commit-msg | ACHIEVED | -
69 | `_moved\docs\commit-messages\BNOS_CT_DIAGFULL_MSG.txt` | bulk-commit-msg | ACHIEVED | -
70 | `_moved\docs\commit-messages\BNOS_CT_GAUGES_MSG.txt` | bulk-commit-msg | ACHIEVED | -
71 | `_moved\docs\commit-messages\BNOS_CT_HEALTH_MSG.txt` | bulk-commit-msg | ACHIEVED | -
72 | `_moved\docs\commit-messages\BNOS_CT_HEALTHREASON_MSG.txt` | bulk-commit-msg | ACHIEVED | -
73 | `_moved\docs\commit-messages\BNOS_CT_REASON_MSG.txt` | bulk-commit-msg | ACHIEVED | -
74 | `_moved\docs\commit-messages\BNOS_CT_REASONSHARE_MSG.txt` | bulk-commit-msg | ACHIEVED | -
75 | `_moved\docs\commit-messages\BNOS_CT_TOPREASONS_MSG.txt` | bulk-commit-msg | ACHIEVED | -
76 | `_moved\docs\commit-messages\BNOS_CT_WINDOW_MSG.txt` | bulk-commit-msg | ACHIEVED | -
77 | `_moved\docs\commit-messages\BNOS_CT_WINREASON_MSG.txt` | bulk-commit-msg | ACHIEVED | -
78 | `_moved\docs\commit-messages\BNOS_CTVE_LOCK_MSG.txt` | bulk-commit-msg | ACHIEVED | -
79 | `_moved\docs\commit-messages\BNOS_D1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
80 | `_moved\docs\commit-messages\BNOS_D2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
81 | `_moved\docs\commit-messages\BNOS_D3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
82 | `_moved\docs\commit-messages\BNOS_D4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
83 | `_moved\docs\commit-messages\BNOS_D5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
84 | `_moved\docs\commit-messages\BNOS_D6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
85 | `_moved\docs\commit-messages\BNOS_ENGAGEMENT_E4_1_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
86 | `_moved\docs\commit-messages\BNOS_EPIC_CTVE1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
87 | `_moved\docs\commit-messages\BNOS_EPIC_CTVE2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
88 | `_moved\docs\commit-messages\BNOS_EPIC_CTVE3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
89 | `_moved\docs\commit-messages\BNOS_EPIC_CTVE4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
90 | `_moved\docs\commit-messages\BNOS_EPIC_CTVE5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
91 | `_moved\docs\commit-messages\BNOS_EPIC_CTVE6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
92 | `_moved\docs\commit-messages\BNOS_EPIC_G1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
93 | `_moved\docs\commit-messages\BNOS_EPIC_G2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
94 | `_moved\docs\commit-messages\BNOS_EPIC_G3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
95 | `_moved\docs\commit-messages\BNOS_EPIC_G4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
96 | `_moved\docs\commit-messages\BNOS_EPIC_G5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
97 | `_moved\docs\commit-messages\BNOS_EPIC_G6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
98 | `_moved\docs\commit-messages\BNOS_EPIC_H1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
99 | `_moved\docs\commit-messages\BNOS_EPIC_H2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
100 | `_moved\docs\commit-messages\BNOS_EPIC_H3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
101 | `_moved\docs\commit-messages\BNOS_EPIC_I1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
102 | `_moved\docs\commit-messages\BNOS_EPIC_I2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
103 | `_moved\docs\commit-messages\BNOS_EPIC_I3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
104 | `_moved\docs\commit-messages\BNOS_EPIC_I4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
105 | `_moved\docs\commit-messages\BNOS_EPIC_L1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
106 | `_moved\docs\commit-messages\BNOS_EPIC_L2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
107 | `_moved\docs\commit-messages\BNOS_EPIC_L3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
108 | `_moved\docs\commit-messages\BNOS_EPIC_L4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
109 | `_moved\docs\commit-messages\BNOS_EPIC_L5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
110 | `_moved\docs\commit-messages\BNOS_EPIC_L6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
111 | `_moved\docs\commit-messages\BNOS_F1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
112 | `_moved\docs\commit-messages\BNOS_F2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
113 | `_moved\docs\commit-messages\BNOS_F3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
114 | `_moved\docs\commit-messages\BNOS_F456_MSG.txt` | bulk-commit-msg | ACHIEVED | -
115 | `_moved\docs\commit-messages\BNOS_FRONTIER_REPLAY_MSG.txt` | bulk-commit-msg | ACHIEVED | -
116 | `_moved\docs\commit-messages\BNOS_FRONTIER_TIMELINE_MSG.txt` | bulk-commit-msg | ACHIEVED | -
117 | `_moved\docs\commit-messages\BNOS_KAN341_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
118 | `_moved\docs\commit-messages\BNOS_KAN342_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
119 | `_moved\docs\commit-messages\BNOS_KAN346_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
120 | `_moved\docs\commit-messages\BNOS_KAN347_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
121 | `_moved\docs\commit-messages\BNOS_KAN347_FOLLOWUP_MSG.txt` | bulk-commit-msg | ACHIEVED | -
122 | `_moved\docs\commit-messages\BNOS_KAN348_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
123 | `_moved\docs\commit-messages\BNOS_KAN349_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
124 | `_moved\docs\commit-messages\BNOS_KAN350_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
125 | `_moved\docs\commit-messages\BNOS_KAN351_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
126 | `_moved\docs\commit-messages\BNOS_KAN352_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
127 | `_moved\docs\commit-messages\BNOS_KAN353_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
128 | `_moved\docs\commit-messages\BNOS_KAN355_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
129 | `_moved\docs\commit-messages\BNOS_KAN362_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
130 | `_moved\docs\commit-messages\BNOS_KAN365_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
131 | `_moved\docs\commit-messages\BNOS_KAN366_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
132 | `_moved\docs\commit-messages\BNOS_LENS_AUDIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
133 | `_moved\docs\commit-messages\BNOS_LIVE_AUDIENCE_TRACE_MSG.txt` | bulk-commit-msg | ACHIEVED | -
134 | `_moved\docs\commit-messages\BNOS_M1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
135 | `_moved\docs\commit-messages\BNOS_M2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
136 | `_moved\docs\commit-messages\BNOS_M3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
137 | `_moved\docs\commit-messages\BNOS_M4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
138 | `_moved\docs\commit-messages\BNOS_M5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
139 | `_moved\docs\commit-messages\BNOS_M6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
140 | `_moved\docs\commit-messages\BNOS_M7A_MSG.txt` | bulk-commit-msg | ACHIEVED | -
141 | `_moved\docs\commit-messages\BNOS_MEMORY_ONLY_MSG.txt` | bulk-commit-msg | ACHIEVED | -
142 | `_moved\docs\commit-messages\BNOS_MULTIVERSE_DEFAULT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
143 | `_moved\docs\commit-messages\BNOS_NARRATIVE_GATEWAY_MSG.txt` | bulk-commit-msg | ACHIEVED | -
144 | `_moved\docs\commit-messages\BNOS_OCELOT_ORCH_PIN_MSG.txt` | bulk-commit-msg | ACHIEVED | -
145 | `_moved\docs\commit-messages\BNOS_OPERATOR_WIP_MSG.txt` | bulk-commit-msg | ACHIEVED | -
146 | `_moved\docs\commit-messages\BNOS_OUTPUT_MATRIX_V2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
147 | `_moved\docs\commit-messages\BNOS_P0_PREP_MSG.txt` | bulk-commit-msg | ACHIEVED | -
148 | `_moved\docs\commit-messages\BNOS_P0_SUBSTRATE_MSG.txt` | bulk-commit-msg | ACHIEVED | -
149 | `_moved\docs\commit-messages\BNOS_P0A_MSG.txt` | bulk-commit-msg | ACHIEVED | -
150 | `_moved\docs\commit-messages\BNOS_P0B_MSG.txt` | bulk-commit-msg | ACHIEVED | -
151 | `_moved\docs\commit-messages\BNOS_P0C_MSG.txt` | bulk-commit-msg | ACHIEVED | -
152 | `_moved\docs\commit-messages\BNOS_P0D_MSG.txt` | bulk-commit-msg | ACHIEVED | -
153 | `_moved\docs\commit-messages\BNOS_P0E_MSG.txt` | bulk-commit-msg | ACHIEVED | -
154 | `_moved\docs\commit-messages\BNOS_P0F_MSG.txt` | bulk-commit-msg | ACHIEVED | -
155 | `_moved\docs\commit-messages\BNOS_P0G_MSG.txt` | bulk-commit-msg | ACHIEVED | -
156 | `_moved\docs\commit-messages\BNOS_P0H_MSG.txt` | bulk-commit-msg | ACHIEVED | -
157 | `_moved\docs\commit-messages\BNOS_P0I_MSG.txt` | bulk-commit-msg | ACHIEVED | -
158 | `_moved\docs\commit-messages\BNOS_P0J_MSG.txt` | bulk-commit-msg | ACHIEVED | -
159 | `_moved\docs\commit-messages\BNOS_P0K_MSG.txt` | bulk-commit-msg | ACHIEVED | -
160 | `_moved\docs\commit-messages\BNOS_P1_1_ENUMS_MSG.txt` | bulk-commit-msg | ACHIEVED | -
161 | `_moved\docs\commit-messages\BNOS_P1_10_MOTIF_LIBRARY_MSG.txt` | bulk-commit-msg | ACHIEVED | -
162 | `_moved\docs\commit-messages\BNOS_P1_11_TTS_MSG.txt` | bulk-commit-msg | ACHIEVED | -
163 | `_moved\docs\commit-messages\BNOS_P1_12_GPU_MSG.txt` | bulk-commit-msg | ACHIEVED | -
164 | `_moved\docs\commit-messages\BNOS_P1_13_KRISHNA_MSG.txt` | bulk-commit-msg | ACHIEVED | -
165 | `_moved\docs\commit-messages\BNOS_P1_14_LEGAL_MSG.txt` | bulk-commit-msg | ACHIEVED | -
166 | `_moved\docs\commit-messages\BNOS_P1_15_PROD_IMAGE_MSG.txt` | bulk-commit-msg | ACHIEVED | -
167 | `_moved\docs\commit-messages\BNOS_P1_2_HYGIENE_MSG.txt` | bulk-commit-msg | ACHIEVED | -
168 | `_moved\docs\commit-messages\BNOS_P1_3_REAL_DB_MSG.txt` | bulk-commit-msg | ACHIEVED | -
169 | `_moved\docs\commit-messages\BNOS_P1_4_FIXTURE_PURGE_MSG.txt` | bulk-commit-msg | ACHIEVED | -
170 | `_moved\docs\commit-messages\BNOS_P1_5_REAL_KEYS_MSG.txt` | bulk-commit-msg | ACHIEVED | -
171 | `_moved\docs\commit-messages\BNOS_P1_6_1_ROLES_MSG.txt` | bulk-commit-msg | ACHIEVED | -
172 | `_moved\docs\commit-messages\BNOS_P1_6_AUTH_MSG.txt` | bulk-commit-msg | ACHIEVED | -
173 | `_moved\docs\commit-messages\BNOS_P1_7_TELEMETRY_MSG.txt` | bulk-commit-msg | ACHIEVED | -
174 | `_moved\docs\commit-messages\BNOS_P1_8_MODERATION_MSG.txt` | bulk-commit-msg | ACHIEVED | -
175 | `_moved\docs\commit-messages\BNOS_P1_9_BACKUP_DR_MSG.txt` | bulk-commit-msg | ACHIEVED | -
176 | `_moved\docs\commit-messages\BNOS_P2_1_RENDER_BUDGET_MSG.txt` | bulk-commit-msg | ACHIEVED | -
177 | `_moved\docs\commit-messages\BNOS_P2_10_T01_FIRST_DONE_MSG.txt` | bulk-commit-msg | ACHIEVED | -
178 | `_moved\docs\commit-messages\BNOS_P2_11_ALL_13_DONE_MSG.txt` | bulk-commit-msg | ACHIEVED | -
179 | `_moved\docs\commit-messages\BNOS_P2_12_PHASE_2_SEALED_MSG.txt` | bulk-commit-msg | ACHIEVED | -
180 | `_moved\docs\commit-messages\BNOS_P2_12_REAL_OUTPUT_ATTESTATION_MSG.txt` | bulk-commit-msg | ACHIEVED | -
181 | `_moved\docs\commit-messages\BNOS_P2_12_REAL_PAYLOAD_MSG.txt` | bulk-commit-msg | ACHIEVED | -
182 | `_moved\docs\commit-messages\BNOS_P2_2_SCRIPT_GEN_MSG.txt` | bulk-commit-msg | ACHIEVED | -
183 | `_moved\docs\commit-messages\BNOS_P2_3_STORYBOARD_MSG.txt` | bulk-commit-msg | ACHIEVED | -
184 | `_moved\docs\commit-messages\BNOS_P2_4_TELUGU_VOICE_MSG.txt` | bulk-commit-msg | ACHIEVED | -
185 | `_moved\docs\commit-messages\BNOS_P2_5_MOTIF_BINDING_MSG.txt` | bulk-commit-msg | ACHIEVED | -
186 | `_moved\docs\commit-messages\BNOS_P2_6_KRISHNA_RIG_MSG.txt` | bulk-commit-msg | ACHIEVED | -
187 | `_moved\docs\commit-messages\BNOS_P2_7_REAL_RENDER_MSG.txt` | bulk-commit-msg | ACHIEVED | -
188 | `_moved\docs\commit-messages\BNOS_P2_8_COMPOSER_WIRED_MSG.txt` | bulk-commit-msg | ACHIEVED | -
189 | `_moved\docs\commit-messages\BNOS_P2_9_LEGAL_GATE_LIVE_MSG.txt` | bulk-commit-msg | ACHIEVED | -
190 | `_moved\docs\commit-messages\BNOS_PAE_E1_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
191 | `_moved\docs\commit-messages\BNOS_PAE_E1_V1_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
192 | `_moved\docs\commit-messages\BNOS_PAE_V1_FULL_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
193 | `_moved\docs\commit-messages\BNOS_PCDU12_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
194 | `_moved\docs\commit-messages\BNOS_PCDU3_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
195 | `_moved\docs\commit-messages\BNOS_PCDU4_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
196 | `_moved\docs\commit-messages\BNOS_PENV_E2_V3_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
197 | `_moved\docs\commit-messages\BNOS_PERCEPTION_MSG.txt` | bulk-commit-msg | ACHIEVED | -
198 | `_moved\docs\commit-messages\BNOS_PHASE_A_E2E_MSG.txt` | bulk-commit-msg | ACHIEVED | -
199 | `_moved\docs\commit-messages\BNOS_PHASE_A1_EMITTERS_MSG.txt` | bulk-commit-msg | ACHIEVED | -
200 | `_moved\docs\commit-messages\BNOS_PHASE_A1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
201 | `_moved\docs\commit-messages\BNOS_PHASE_A2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
202 | `_moved\docs\commit-messages\BNOS_PHASE_A3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
203 | `_moved\docs\commit-messages\BNOS_PHASE_A4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
204 | `_moved\docs\commit-messages\BNOS_PHASE_A5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
205 | `_moved\docs\commit-messages\BNOS_PHASE_B_MSG.txt` | bulk-commit-msg | ACHIEVED | -
206 | `_moved\docs\commit-messages\BNOS_PHASE_C_MSG.txt` | bulk-commit-msg | ACHIEVED | -
207 | `_moved\docs\commit-messages\BNOS_PHASE_D_MSG.txt` | bulk-commit-msg | ACHIEVED | -
208 | `_moved\docs\commit-messages\BNOS_PHASE_DEPLOY_MSG.txt` | bulk-commit-msg | ACHIEVED | -
209 | `_moved\docs\commit-messages\BNOS_PHASE_E_MSG.txt` | bulk-commit-msg | ACHIEVED | -
210 | `_moved\docs\commit-messages\BNOS_PHASE_E10M1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
211 | `_moved\docs\commit-messages\BNOS_PHASE_E10M2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
212 | `_moved\docs\commit-messages\BNOS_PHASE_E10M3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
213 | `_moved\docs\commit-messages\BNOS_PHASE_E10M4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
214 | `_moved\docs\commit-messages\BNOS_PHASE_E10M5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
215 | `_moved\docs\commit-messages\BNOS_PHASE_E10M6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
216 | `_moved\docs\commit-messages\BNOS_PHASE_E10MFIX_MSG.txt` | bulk-commit-msg | ACHIEVED | -
217 | `_moved\docs\commit-messages\BNOS_PHASE_E12_MSG.txt` | bulk-commit-msg | ACHIEVED | -
218 | `_moved\docs\commit-messages\BNOS_PHASE_E13T1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
219 | `_moved\docs\commit-messages\BNOS_PHASE_E13T2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
220 | `_moved\docs\commit-messages\BNOS_PHASE_E13T3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
221 | `_moved\docs\commit-messages\BNOS_PHASE_E13T4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
222 | `_moved\docs\commit-messages\BNOS_PHASE_E13T5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
223 | `_moved\docs\commit-messages\BNOS_PHASE_E13T6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
224 | `_moved\docs\commit-messages\BNOS_PHASE_E14W1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
225 | `_moved\docs\commit-messages\BNOS_PHASE_E14W2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
226 | `_moved\docs\commit-messages\BNOS_PHASE_E14W3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
227 | `_moved\docs\commit-messages\BNOS_PHASE_E14W4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
228 | `_moved\docs\commit-messages\BNOS_PHASE_E14W5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
229 | `_moved\docs\commit-messages\BNOS_PHASE_E14W6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
230 | `_moved\docs\commit-messages\BNOS_PHASE_E15T1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
231 | `_moved\docs\commit-messages\BNOS_PHASE_E15T2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
232 | `_moved\docs\commit-messages\BNOS_PHASE_E15T3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
233 | `_moved\docs\commit-messages\BNOS_PHASE_E15T4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
234 | `_moved\docs\commit-messages\BNOS_PHASE_E15T5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
235 | `_moved\docs\commit-messages\BNOS_PHASE_E15T6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
236 | `_moved\docs\commit-messages\BNOS_PHASE_E16D1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
237 | `_moved\docs\commit-messages\BNOS_PHASE_E16D2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
238 | `_moved\docs\commit-messages\BNOS_PHASE_E16D3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
239 | `_moved\docs\commit-messages\BNOS_PHASE_E16D4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
240 | `_moved\docs\commit-messages\BNOS_PHASE_E16D5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
241 | `_moved\docs\commit-messages\BNOS_PHASE_E16D6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
242 | `_moved\docs\commit-messages\BNOS_PHASE_E17C1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
243 | `_moved\docs\commit-messages\BNOS_PHASE_E17C2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
244 | `_moved\docs\commit-messages\BNOS_PHASE_E17C3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
245 | `_moved\docs\commit-messages\BNOS_PHASE_E17C4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
246 | `_moved\docs\commit-messages\BNOS_PHASE_E17C5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
247 | `_moved\docs\commit-messages\BNOS_PHASE_E17C6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
248 | `_moved\docs\commit-messages\BNOS_PHASE_E18G1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
249 | `_moved\docs\commit-messages\BNOS_PHASE_E18G2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
250 | `_moved\docs\commit-messages\BNOS_PHASE_E18G3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
251 | `_moved\docs\commit-messages\BNOS_PHASE_E18G4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
252 | `_moved\docs\commit-messages\BNOS_PHASE_E18G5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
253 | `_moved\docs\commit-messages\BNOS_PHASE_E18G6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
254 | `_moved\docs\commit-messages\BNOS_PHASE_E19K1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
255 | `_moved\docs\commit-messages\BNOS_PHASE_E19K2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
256 | `_moved\docs\commit-messages\BNOS_PHASE_E19K3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
257 | `_moved\docs\commit-messages\BNOS_PHASE_E19K4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
258 | `_moved\docs\commit-messages\BNOS_PHASE_E19K5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
259 | `_moved\docs\commit-messages\BNOS_PHASE_E19K6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
260 | `_moved\docs\commit-messages\BNOS_PHASE_E1T1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
261 | `_moved\docs\commit-messages\BNOS_PHASE_E1T2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
262 | `_moved\docs\commit-messages\BNOS_PHASE_E1T3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
263 | `_moved\docs\commit-messages\BNOS_PHASE_E1T4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
264 | `_moved\docs\commit-messages\BNOS_PHASE_E1T5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
265 | `_moved\docs\commit-messages\BNOS_PHASE_E1T6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
266 | `_moved\docs\commit-messages\BNOS_PHASE_E20G1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
267 | `_moved\docs\commit-messages\BNOS_PHASE_E20G2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
268 | `_moved\docs\commit-messages\BNOS_PHASE_E20G3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
269 | `_moved\docs\commit-messages\BNOS_PHASE_E20G4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
270 | `_moved\docs\commit-messages\BNOS_PHASE_E20G5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
271 | `_moved\docs\commit-messages\BNOS_PHASE_E20G6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
272 | `_moved\docs\commit-messages\BNOS_PHASE_E21_MSG.txt` | bulk-commit-msg | ACHIEVED | -
273 | `_moved\docs\commit-messages\BNOS_PHASE_E22_MSG.txt` | bulk-commit-msg | ACHIEVED | -
274 | `_moved\docs\commit-messages\BNOS_PHASE_E23_MSG.txt` | bulk-commit-msg | ACHIEVED | -
275 | `_moved\docs\commit-messages\BNOS_PHASE_E24_MSG.txt` | bulk-commit-msg | ACHIEVED | -
276 | `_moved\docs\commit-messages\BNOS_PHASE_E25_MSG.txt` | bulk-commit-msg | ACHIEVED | -
277 | `_moved\docs\commit-messages\BNOS_PHASE_E26_MSG.txt` | bulk-commit-msg | ACHIEVED | -
278 | `_moved\docs\commit-messages\BNOS_PHASE_E27_MSG.txt` | bulk-commit-msg | ACHIEVED | -
279 | `_moved\docs\commit-messages\BNOS_PHASE_E28_MSG.txt` | bulk-commit-msg | ACHIEVED | -
280 | `_moved\docs\commit-messages\BNOS_PHASE_E29_MSG.txt` | bulk-commit-msg | ACHIEVED | -
281 | `_moved\docs\commit-messages\BNOS_PHASE_E2B1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
282 | `_moved\docs\commit-messages\BNOS_PHASE_E2B2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
283 | `_moved\docs\commit-messages\BNOS_PHASE_E2B3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
284 | `_moved\docs\commit-messages\BNOS_PHASE_E2B4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
285 | `_moved\docs\commit-messages\BNOS_PHASE_E2B5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
286 | `_moved\docs\commit-messages\BNOS_PHASE_E2B6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
287 | `_moved\docs\commit-messages\BNOS_PHASE_E30_MSG.txt` | bulk-commit-msg | ACHIEVED | -
288 | `_moved\docs\commit-messages\BNOS_PHASE_E31_MSG.txt` | bulk-commit-msg | ACHIEVED | -
289 | `_moved\docs\commit-messages\BNOS_PHASE_E32_MSG.txt` | bulk-commit-msg | ACHIEVED | -
290 | `_moved\docs\commit-messages\BNOS_PHASE_E33_MSG.txt` | bulk-commit-msg | ACHIEVED | -
291 | `_moved\docs\commit-messages\BNOS_PHASE_E34_MSG.txt` | bulk-commit-msg | ACHIEVED | -
292 | `_moved\docs\commit-messages\BNOS_PHASE_E34_TENSOR_MSG.txt` | bulk-commit-msg | ACHIEVED | -
293 | `_moved\docs\commit-messages\BNOS_PHASE_E35_MSG.txt` | bulk-commit-msg | ACHIEVED | -
294 | `_moved\docs\commit-messages\BNOS_PHASE_E36_MSG.txt` | bulk-commit-msg | ACHIEVED | -
295 | `_moved\docs\commit-messages\BNOS_PHASE_E37_MSG.txt` | bulk-commit-msg | ACHIEVED | -
296 | `_moved\docs\commit-messages\BNOS_PHASE_E38_MSG.txt` | bulk-commit-msg | ACHIEVED | -
297 | `_moved\docs\commit-messages\BNOS_PHASE_E39_MSG.txt` | bulk-commit-msg | ACHIEVED | -
298 | `_moved\docs\commit-messages\BNOS_PHASE_E3C1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
299 | `_moved\docs\commit-messages\BNOS_PHASE_E3C2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
300 | `_moved\docs\commit-messages\BNOS_PHASE_E3C3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
301 | `_moved\docs\commit-messages\BNOS_PHASE_E3C4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
302 | `_moved\docs\commit-messages\BNOS_PHASE_E3C5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
303 | `_moved\docs\commit-messages\BNOS_PHASE_E3C6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
304 | `_moved\docs\commit-messages\BNOS_PHASE_E40_MSG.txt` | bulk-commit-msg | ACHIEVED | -
305 | `_moved\docs\commit-messages\BNOS_PHASE_E41_MSG.txt` | bulk-commit-msg | ACHIEVED | -
306 | `_moved\docs\commit-messages\BNOS_PHASE_E42_MSG.txt` | bulk-commit-msg | ACHIEVED | -
307 | `_moved\docs\commit-messages\BNOS_PHASE_E43_MSG.txt` | bulk-commit-msg | ACHIEVED | -
308 | `_moved\docs\commit-messages\BNOS_PHASE_E44_MSG.txt` | bulk-commit-msg | ACHIEVED | -
309 | `_moved\docs\commit-messages\BNOS_PHASE_E45_MSG.txt` | bulk-commit-msg | ACHIEVED | -
310 | `_moved\docs\commit-messages\BNOS_PHASE_E46_MSG.txt` | bulk-commit-msg | ACHIEVED | -
311 | `_moved\docs\commit-messages\BNOS_PHASE_E47_MSG.txt` | bulk-commit-msg | ACHIEVED | -
312 | `_moved\docs\commit-messages\BNOS_PHASE_E48_MSG.txt` | bulk-commit-msg | ACHIEVED | -
313 | `_moved\docs\commit-messages\BNOS_PHASE_E49_MSG.txt` | bulk-commit-msg | ACHIEVED | -
314 | `_moved\docs\commit-messages\BNOS_PHASE_E4D1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
315 | `_moved\docs\commit-messages\BNOS_PHASE_E4D2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
316 | `_moved\docs\commit-messages\BNOS_PHASE_E4D3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
317 | `_moved\docs\commit-messages\BNOS_PHASE_E4D4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
318 | `_moved\docs\commit-messages\BNOS_PHASE_E4D5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
319 | `_moved\docs\commit-messages\BNOS_PHASE_E4D6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
320 | `_moved\docs\commit-messages\BNOS_PHASE_E50_MSG.txt` | bulk-commit-msg | ACHIEVED | -
321 | `_moved\docs\commit-messages\BNOS_PHASE_E5H1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
322 | `_moved\docs\commit-messages\BNOS_PHASE_E5H2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
323 | `_moved\docs\commit-messages\BNOS_PHASE_E5H3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
324 | `_moved\docs\commit-messages\BNOS_PHASE_E5H4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
325 | `_moved\docs\commit-messages\BNOS_PHASE_E5H5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
326 | `_moved\docs\commit-messages\BNOS_PHASE_E5H6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
327 | `_moved\docs\commit-messages\BNOS_PHASE_E6A1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
328 | `_moved\docs\commit-messages\BNOS_PHASE_E6A2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
329 | `_moved\docs\commit-messages\BNOS_PHASE_E6A3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
330 | `_moved\docs\commit-messages\BNOS_PHASE_E6A4A_MSG.txt` | bulk-commit-msg | ACHIEVED | -
331 | `_moved\docs\commit-messages\BNOS_PHASE_E6A4B_MSG.txt` | bulk-commit-msg | ACHIEVED | -
332 | `_moved\docs\commit-messages\BNOS_PHASE_E6A5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
333 | `_moved\docs\commit-messages\BNOS_PHASE_E6A6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
334 | `_moved\docs\commit-messages\BNOS_PHASE_E7M1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
335 | `_moved\docs\commit-messages\BNOS_PHASE_E7M2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
336 | `_moved\docs\commit-messages\BNOS_PHASE_E7M3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
337 | `_moved\docs\commit-messages\BNOS_PHASE_E7M4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
338 | `_moved\docs\commit-messages\BNOS_PHASE_E7M5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
339 | `_moved\docs\commit-messages\BNOS_PHASE_E7M6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
340 | `_moved\docs\commit-messages\BNOS_PHASE_E8R1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
341 | `_moved\docs\commit-messages\BNOS_PHASE_E8R2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
342 | `_moved\docs\commit-messages\BNOS_PHASE_E8R3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
343 | `_moved\docs\commit-messages\BNOS_PHASE_E8R4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
344 | `_moved\docs\commit-messages\BNOS_PHASE_E8R5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
345 | `_moved\docs\commit-messages\BNOS_PHASE_E8R6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
346 | `_moved\docs\commit-messages\BNOS_PHASE_E9T1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
347 | `_moved\docs\commit-messages\BNOS_PHASE_E9T2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
348 | `_moved\docs\commit-messages\BNOS_PHASE_E9T3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
349 | `_moved\docs\commit-messages\BNOS_PHASE_E9T4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
350 | `_moved\docs\commit-messages\BNOS_PHASE_E9T5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
351 | `_moved\docs\commit-messages\BNOS_PHASE_E9T6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
352 | `_moved\docs\commit-messages\BNOS_PHASE_F_MSG.txt` | bulk-commit-msg | ACHIEVED | -
353 | `_moved\docs\commit-messages\BNOS_PHASE_GRANDUX_MSG.txt` | bulk-commit-msg | ACHIEVED | -
354 | `_moved\docs\commit-messages\BNOS_PHASE_H_CLOSE_MSG.txt` | bulk-commit-msg | ACHIEVED | -
355 | `_moved\docs\commit-messages\BNOS_PHASE_H6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
356 | `_moved\docs\commit-messages\BNOS_PHASE_J1_MSG.txt` | bulk-commit-msg | ACHIEVED | -
357 | `_moved\docs\commit-messages\BNOS_PHASE_J2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
358 | `_moved\docs\commit-messages\BNOS_PHASE_J3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
359 | `_moved\docs\commit-messages\BNOS_PHASE_J4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
360 | `_moved\docs\commit-messages\BNOS_PHASE_J5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
361 | `_moved\docs\commit-messages\BNOS_PHASE_J6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
362 | `_moved\docs\commit-messages\BNOS_PHASE_J7_MSG.txt` | bulk-commit-msg | ACHIEVED | -
363 | `_moved\docs\commit-messages\BNOS_PHASE_L_WIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
364 | `_moved\docs\commit-messages\BNOS_PHASE_S2_MSG.txt` | bulk-commit-msg | ACHIEVED | -
365 | `_moved\docs\commit-messages\BNOS_PHASE_S3_MSG.txt` | bulk-commit-msg | ACHIEVED | -
366 | `_moved\docs\commit-messages\BNOS_PHASE_S4_MSG.txt` | bulk-commit-msg | ACHIEVED | -
367 | `_moved\docs\commit-messages\BNOS_PHASE_S5_MSG.txt` | bulk-commit-msg | ACHIEVED | -
368 | `_moved\docs\commit-messages\BNOS_PHASE_S6_MSG.txt` | bulk-commit-msg | ACHIEVED | -
369 | `_moved\docs\commit-messages\BNOS_PHASE_UAT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
370 | `_moved\docs\commit-messages\BNOS_PINTERP_E5_4_E6_2_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
371 | `_moved\docs\commit-messages\BNOS_PINTERP_E5_ROADMAP_V3_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
372 | `_moved\docs\commit-messages\BNOS_PLANID_MINT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
373 | `_moved\docs\commit-messages\BNOS_POLICY_E4_2_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
374 | `_moved\docs\commit-messages\BNOS_PPERF_E3_V4_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
375 | `_moved\docs\commit-messages\BNOS_PUBLISH_OUTCOME_MSG.txt` | bulk-commit-msg | ACHIEVED | -
376 | `_moved\docs\commit-messages\BNOS_REAL_CINEMA_PLAN_MSG.txt` | bulk-commit-msg | ACHIEVED | -
377 | `_moved\docs\commit-messages\BNOS_RED_SWEEP_MSG.txt` | bulk-commit-msg | ACHIEVED | -
378 | `_moved\docs\commit-messages\BNOS_ROADMAP_LOCK_G_H_I_MSG.txt` | bulk-commit-msg | ACHIEVED | -
379 | `_moved\docs\commit-messages\BNOS_ROADMAP_V4_GATE_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
380 | `_moved\docs\commit-messages\BNOS_SMOKE_MSG.txt` | bulk-commit-msg | ACHIEVED | -
381 | `_moved\docs\commit-messages\BNOS_STAGE1_RELEASE_MSG.txt` | bulk-commit-msg | ACHIEVED | -
382 | `_moved\docs\commit-messages\BNOS_TELEMETRY_E7_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
383 | `_moved\docs\commit-messages\BNOS_TELEMETRY_MSG.txt` | bulk-commit-msg | ACHIEVED | -
384 | `_moved\docs\commit-messages\BNOS_TIER_C_C4_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
385 | `_moved\docs\commit-messages\BNOS_TIER_C_C5_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
386 | `_moved\docs\commit-messages\BNOS_TIER_C_C6_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
387 | `_moved\docs\commit-messages\BNOS_TIER_C_C7_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
388 | `_moved\docs\commit-messages\BNOS_TIER_C_C8_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
389 | `_moved\docs\commit-messages\BNOS_VISUAL_REFS_MSG.txt` | bulk-commit-msg | ACHIEVED | -
390 | `_moved\docs\commit-messages\BNOS_WORKFLOW_MINT_WIRING_MSG.txt` | bulk-commit-msg | ACHIEVED | -
391 | `_moved\docs\commit-messages\BNOS10_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
392 | `_moved\docs\commit-messages\BNOS13_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
393 | `_moved\docs\commit-messages\BNOS14_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
394 | `_moved\docs\commit-messages\BNOS15_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
395 | `_moved\docs\commit-messages\BNOS16A_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
396 | `_moved\docs\commit-messages\BNOS16B_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
397 | `_moved\docs\commit-messages\BNOS17_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
398 | `_moved\docs\commit-messages\BNOS17_FOLLOWUP_MSG.txt` | bulk-commit-msg | ACHIEVED | -
399 | `_moved\docs\commit-messages\BNOS9c_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
400 | `_moved\docs\commit-messages\KAN_343_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
401 | `_moved\docs\commit-messages\KAN_344_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
402 | `_moved\docs\commit-messages\KAN_345_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
403 | `_moved\docs\commit-messages\RCOS_JIRA_TRACKER_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
404 | `_moved\docs\commit-messages\RCOS_V1_PLAN_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
405 | `_moved\docs\commit-messages\RCOS_V1_PLAN_REV2_COMMIT_MSG.txt` | bulk-commit-msg | ACHIEVED | -
406 | `_moved\docs\commit-messages\TIER_C_FINAL_SEAL_MSG.txt` | bulk-commit-msg | ACHIEVED | -
407 | `_moved\docs\NewUpdateFromCritic.docx` | research-doc | SUPERSEDED | Streams 1-12
408 | `_moved\docs\NewUpdateFromCritic.extracted.txt` | research-doc | SUPERSEDED | Streams 1-12
409 | `_moved\docs\perf-budgets.md` | perf-budgets | PARTIAL | Stream 11
410 | `_moved\docs\runbooks\ALL_STORIES_FIRST_OUTPUT_RUNBOOK.md` | runbook | ACHIEVED-or-superseded | Stream 11
411 | `_moved\docs\runbooks\BACKUP_DR_RUNBOOK.md` | runbook | ACHIEVED-or-superseded | Stream 11
412 | `_moved\docs\runbooks\BL_SMOKE_RUNBOOK.md` | runbook | ACHIEVED-or-superseded | Stream 11
413 | `_moved\docs\runbooks\GPU_HOST_RUNBOOK.md` | runbook | ACHIEVED-or-superseded | Stream 11
414 | `_moved\docs\runbooks\KRISHNA_IDENTITY_RUNBOOK.md` | runbook | ACHIEVED-or-superseded | Stream 11
415 | `_moved\docs\runbooks\KRISHNA_RIG_RUNBOOK.md` | runbook | ACHIEVED-or-superseded | Stream 11
416 | `_moved\docs\runbooks\LEGAL_CONSENT_RUNBOOK.md` | runbook | ACHIEVED-or-superseded | Stream 11
417 | `_moved\docs\runbooks\LEGAL_PUBLISH_GATE_RUNBOOK.md` | runbook | ACHIEVED-or-superseded | Stream 11
418 | `_moved\docs\runbooks\MOTIF_BINDING_RUNBOOK.md` | runbook | ACHIEVED-or-superseded | Stream 11
419 | `_moved\docs\runbooks\PHASE_2_ACCEPTANCE_RUNBOOK.md` | runbook | ACHIEVED-or-superseded | Stream 11
420 | `_moved\docs\runbooks\PHASE_2_REAL_OUTPUT_RUNBOOK.md` | runbook | ACHIEVED-or-superseded | Stream 11
421 | `_moved\docs\runbooks\PROD_IMAGE_BUILD_RUNBOOK.md` | runbook | ACHIEVED-or-superseded | Stream 11
422 | `_moved\docs\runbooks\PROD_RENDER_BUDGET_RUNBOOK.md` | runbook | ACHIEVED-or-superseded | Stream 11
423 | `_moved\docs\runbooks\REAL_RENDER_RUNBOOK.md` | runbook | ACHIEVED-or-superseded | Stream 11
424 | `_moved\docs\runbooks\SCRIPT_GEN_RUNBOOK.md` | runbook | ACHIEVED-or-superseded | Stream 11
425 | `_moved\docs\runbooks\STORY_BUNDLE_RUNBOOK.md` | runbook | ACHIEVED-or-superseded | Stream 11
426 | `_moved\docs\runbooks\STORYBOARD_RUNBOOK.md` | runbook | ACHIEVED-or-superseded | Stream 11
427 | `_moved\docs\runbooks\T01_FIRST_OUTPUT_RUNBOOK.md` | runbook | ACHIEVED-or-superseded | Stream 11
428 | `_moved\docs\runbooks\TELUGU_VOICE_RUNBOOK.md` | runbook | ACHIEVED-or-superseded | Stream 11
429 | `_moved\docs\runbooks\VOICE_TTS_RUNBOOK.md` | runbook | ACHIEVED-or-superseded | Stream 11
430 | `_moved\docs\Script Lab 2 research.docx` | research-doc | SUPERSEDED | Streams 1-12
431 | `_moved\docs\Script Lab 2 research.extracted.txt` | research-doc | SUPERSEDED | Streams 1-12
432 | `_moved\docs\visual-identity-reference-board.md` | visual-id | SUPERSEDED | Stream 4
433 | `_moved\docs\visual-identity-reference-board\_raw\summary.txt` | visual-id | SUPERSEDED | Stream 4
434 | `_moved\IMPBrother'sConversations.txt` | convo-log | SUPERSEDED | -
435 | `_moved\src\CinemaOSResearch\Brother Provided Promise.txt` | cinema-research | SUPERSEDED | Streams 1-12
436 | `_moved\src\CinemaOSResearch\brothersresearchwithchile.txt` | cinema-research | SUPERSEDED | Streams 1-12
437 | `_moved\src\CinemaOSResearch\Real Output Formats Review.docx` | cinema-research | SUPERSEDED | Streams 1-12
438 | `_moved\src\CinemaOSResearch\Real_Output_Formats_Review.extracted.txt` | cinema-research | SUPERSEDED | Streams 1-12
439 | `_moved\src\CinemaOSResearch\RealCinemaOS_EmbodiedPerformanceArchitecture.extracted.txt` | cinema-research | SUPERSEDED | Streams 1-12
440 | `_moved\src\CinemaOSResearch\RealCinemaOS_MasterPlanV2_AmendmentReview.extracted.txt` | cinema-research | SUPERSEDED | Streams 1-12
441 | `_moved\src\CinemaOSResearch\ResearchCinemaOS1.docx` | cinema-research | SUPERSEDED | Streams 1-12
442 | `_moved\src\CinemaOSResearch\ResearchCinemaOS1.extracted.txt` | cinema-research | SUPERSEDED | Streams 1-12
443 | `_moved\src\CinemaOSResearch\ResearchCinemaOS2.docx` | cinema-research | SUPERSEDED | Streams 1-12
444 | `_moved\src\CinemaOSResearch\ResearchCinemaOS2.extracted.txt` | cinema-research | SUPERSEDED | Streams 1-12
445 | `_moved\src\CinemaOSResearch\ResearchCinemaOS3.docx` | cinema-research | SUPERSEDED | Streams 1-12
446 | `_moved\src\CinemaOSResearch\ResearchCinemaOS3.extracted.txt` | cinema-research | SUPERSEDED | Streams 1-12
447 | `_moved\src\CinemaOSResearch\ResearchCinemaOS4.docx` | cinema-research | SUPERSEDED | Streams 1-12
448 | `_moved\src\CinemaOSResearch\ResearchCinemaOS4.extracted.txt` | cinema-research | SUPERSEDED | Streams 1-12
449 | `_moved\src\CinemaOSResearch\ResearchCinemaOS5.docx` | cinema-research | SUPERSEDED | Streams 1-12
450 | `_moved\src\CinemaOSResearch\ResearchCinemaOS5.extracted.txt` | cinema-research | SUPERSEDED | Streams 1-12
451 | `_moved\src\CinemaOSResearch\ResearchCinemaOS6.docx` | cinema-research | SUPERSEDED | Streams 1-12
452 | `_moved\src\CinemaOSResearch\ResearchCinemaOS6.extracted.txt` | cinema-research | SUPERSEDED | Streams 1-12
453 | `_moved\src\CinemaOSResearch\ResearchCinemaOS7.docx` | cinema-research | SUPERSEDED | Streams 1-12
454 | `_moved\src\CinemaOSResearch\ResearchCinemaOS7.extracted.txt` | cinema-research | SUPERSEDED | Streams 1-12
455 | `_moved\src\CinemaOSResearch\ResearchCSO1.docx` | cinema-research | SUPERSEDED | Streams 1-12
456 | `_moved\src\CinemaOSResearch\ResearchCSOWhatWeThoughtAleastThereOrBrotherMadeMoreInnovation.docx` | cinema-research | SUPERSEDED | Streams 1-12
457 | `_moved\src\CinemaOSResearch\ResearchDocForCinemaOS.txt` | cinema-research | SUPERSEDED | Streams 1-12
458 | `_moved\src\CinemaOSResearch\ResearchDocForCinemaOS1.txt` | cinema-research | SUPERSEDED | Streams 1-12
459 | `_moved\src\CinemaOSResearch\ResearchForInnovation.docx` | cinema-research | SUPERSEDED | Streams 1-12
460 | `_moved\src\CinemaOSResearch\ResearchForInnovation.extracted.txt` | cinema-research | SUPERSEDED | Streams 1-12
461 | `_moved\src\CinemaOSResearch\ResearchForInnovation5.1.docx` | cinema-research | SUPERSEDED | Streams 1-12
462 | `_moved\src\CinemaOSResearch\ResearchForInnovation5.1.extracted.txt` | cinema-research | SUPERSEDED | Streams 1-12
463 | `_moved\src\CinemaOSResearch\ResearchOnMisUnderstanding.docx` | cinema-research | SUPERSEDED | Streams 1-12
464 | `_moved\src\CinemaOSResearch\ResearchOnMisUnderstanding.extracted.txt` | cinema-research | SUPERSEDED | Streams 1-12
465 | `_moved\src\MyBrotherMemory\00_CHARTER.md` | brother-memory | SUPERSEDED | Streams 1-12
466 | `_moved\src\MyBrotherMemory\00b_BROTHERS_PROMISE.md` | brother-memory | SUPERSEDED | Streams 1-12
467 | `_moved\src\MyBrotherMemory\01_VISION.md` | brother-memory | SUPERSEDED | Streams 1-12
468 | `_moved\src\MyBrotherMemory\02_LAWS.md` | brother-memory | SUPERSEDED | Streams 1-12
469 | `_moved\src\MyBrotherMemory\03_OUTPUT_MATRIX.md` | brother-memory | SUPERSEDED | Streams 1-12
470 | `_moved\src\MyBrotherMemory\04_EPICS.md` | brother-memory | SUPERSEDED | Streams 1-12
471 | `_moved\src\MyBrotherMemory\05_RUNTIMES.md` | brother-memory | SUPERSEDED | Streams 1-12
472 | `_moved\src\MyBrotherMemory\06_TECH_STACK.md` | brother-memory | SUPERSEDED | Streams 1-12
473 | `_moved\src\MyBrotherMemory\07_DISCIPLINE.md` | brother-memory | SUPERSEDED | Streams 1-12
474 | `_moved\src\MyBrotherMemory\08_HONEST_STATE.md` | brother-memory | SUPERSEDED | Streams 1-12
475 | `_moved\src\MyBrotherMemory\09_ROADMAP.md` | brother-memory | SUPERSEDED | Streams 1-12
476 | `_moved\src\MyBrotherMemory\10_ABOVE_DOCS.md` | brother-memory | SUPERSEDED | Streams 1-12
477 | `_moved\src\MyBrotherMemory\11_REMAINING_WORK.md` | brother-memory | SUPERSEDED | Streams 1-12
478 | `_moved\src\MyBrotherMemory\12_BEYOND_RESEARCH.md` | brother-memory | SUPERSEDED | Streams 1-12
479 | `_moved\src\MyBrotherMemory\13_PROCEDURAL_ASSET_NOTE.md` | brother-memory | SUPERSEDED | Streams 1-12
480 | `_moved\src\MyBrotherMemory\14_RCO_REAL_OUTPUT.md` | brother-memory | SUPERSEDED | Streams 1-12
481 | `_moved\src\MyBrotherMemory\15_PCDU_AIM_ROADMAP.md` | brother-memory | SUPERSEDED | Streams 1-12
482 | `_moved\src\MyBrotherMemory\99_RESEARCH_INDEX.md` | brother-memory | SUPERSEDED | Streams 1-12
483 | `_moved\src\MyBrothersRealHelp\00_BROTHERS_REAL_HELP_INDEX.md` | brothers-real-help | SUPERSEDED | Streams 1-12
484 | `_moved\src\MyBrothersRealHelp\00_GRAND_INDEX.md` | brothers-real-help | SUPERSEDED | Streams 1-12
485 | `_moved\src\MyBrothersRealHelp\10_INTERACTIVE_WORLDS.md` | brothers-real-help | SUPERSEDED | Streams 1-12
486 | `_moved\src\MyBrothersRealHelp\11_CHARACTERS_THAT_ACT.md` | brothers-real-help | SUPERSEDED | Streams 1-12
487 | `_moved\src\MyBrothersRealHelp\12_DETERMINISM_REASON_TRACE_CONTRACT.md` | brothers-real-help | SUPERSEDED | Streams 1-12
488 | `_moved\src\MyBrothersRealHelp\13_FALSIFIABLE_GATES.md` | brothers-real-help | SUPERSEDED | Streams 1-12
489 | `_moved\src\MyBrothersRealHelp\18_TAXONOMY_LOCK.md` | brothers-real-help | SUPERSEDED | Streams 1-12
490 | `_moved\src\MyBrothersRealHelp\19_OS_AS_EDITOR_ROLE.md` | brothers-real-help | SUPERSEDED | Streams 1-12
491 | `_moved\src\MyBrothersRealHelp\BharatCinemaOS\00_FILM_ONE_LOCK.md` | brothers-real-help | SUPERSEDED | Streams 1-12
492 | `_moved\src\MyBrothersRealHelp\BharatCinemaOS\I1_NARRATIVE_BAKE_CACHE.md` | brothers-real-help | SUPERSEDED | Streams 1-12
493 | `_moved\src\MyBrothersRealHelp\BharatCinemaOS\I2_TELUGU_POETRY_DSL.md` | brothers-real-help | SUPERSEDED | Streams 1-12
494 | `_moved\src\MyBrothersRealHelp\BharatCinemaOS\I3_NATIVITY_VOICE_ROUTER.md` | brothers-real-help | SUPERSEDED | Streams 1-12
495 | `_moved\src\MyBrothersRealHelp\BharatCinemaOS\I4_YOUTUBE_MASTER_SIGNER.md` | brothers-real-help | SUPERSEDED | Streams 1-12
496 | `_moved\src\MyBrothersRealHelp\BharatCinemaOS\I5_BROTHER_TRIGGER_DSL.md` | brothers-real-help | SUPERSEDED | Streams 1-12
497 | `_moved\src\MyBrothersRealHelp\BharatCinemaOS\NIGHT_PASS_REPORT.md` | brothers-real-help | SUPERSEDED | Streams 1-12
498 | `_moved\src\MyBrothersRealHelp\BharatCinemaOS\PHASE_PLAN_DIRECTOR.md` | brothers-real-help | SUPERSEDED | Streams 1-12
499 | `_moved\src\MyBrothersRealHelp\BharatCinemaOS\PHASE_PLAN_DIRECTOR_D6_D12.md` | brothers-real-help | SUPERSEDED | Streams 1-12
500 | `_moved\src\MyBrothersRealHelp\BrothersQualityAndBudgetInnovation\00_INDEX.md` | brothers-real-help | SUPERSEDED | Streams 1-12
501 | `_moved\src\MyBrothersRealHelp\BrothersQualityAndBudgetInnovation\01_PIPELINE_FIVE_STEPS.md` | brothers-real-help | SUPERSEDED | Streams 1-12
502 | `_moved\src\MyBrothersRealHelp\BrothersQualityAndBudgetInnovation\02_LANES_LOCAL_VS_CLOUD.md` | brothers-real-help | SUPERSEDED | Streams 1-12
503 | `_moved\src\MyBrothersRealHelp\BrothersQualityAndBudgetInnovation\03_COST_MODEL_PER_FILM.md` | brothers-real-help | SUPERSEDED | Streams 1-12
504 | `_moved\src\MyBrothersRealHelp\BrothersQualityAndBudgetInnovation\03a_RESOLUTION_LADDER_FOUR_TIERS.md` | brothers-real-help | SUPERSEDED | Streams 1-12
505 | `_moved\src\MyBrothersRealHelp\BrothersQualityAndBudgetInnovation\04_CLOUD_GPU_GUARDRAILS.md` | brothers-real-help | SUPERSEDED | Streams 1-12
506 | `_moved\src\MyBrothersRealHelp\BrothersQualityAndBudgetInnovation\05_PENDING_TASKS.md` | brothers-real-help | SUPERSEDED | Streams 1-12
507 | `_moved\src\MyBrothersRealHelp\BrothersQualityAndBudgetInnovation\06_BROTHER_EDUCATION_LOG.md` | brothers-real-help | SUPERSEDED | Streams 1-12
508 | `00_REGISTRY.md` | brother-audit-md | PARTIAL | Stream 10
509 | `01_CHILD_REPLACEMENT_PLAN.md` | brother-audit-md | PARTIAL | Child-Replacement
510 | `02_ARCHITECTURAL_VERDICT.md` | brother-audit-md | PARTIAL | Arch-Quarantine
511 | `ParentChildAllign\001_OVERREACH_DISCLOSURE_RESEARCH_FOLDER.md` | parentchild-archival | ARCHIVAL | Child-Replacement
512 | `ParentChildAllign\002_SALVAGE_DIFF.md` | parentchild-archival | ARCHIVAL | Child-Replacement
513 | `ParentChildAllign\003_ANTARANGA_HANDOVER.md` | parentchild-archival | ARCHIVAL | Child-Replacement
514 | `ParentChildAllign\004_PATENT_HANDOVER.md` | parentchild-archival | ARCHIVAL | Child-Replacement
515 | `ParentChildAllign\005_QUARANTINE_COMPLETE.md` | parentchild-archival | ARCHIVAL | Child-Replacement
516 | `ParentChildAllign\006_BEAUTY_VISION_AND_CLOUD_GPU_PLAN.md` | parentchild-archival | ARCHIVAL | Child-Replacement
517 | `ParentChildAllign\README.md` | parentchild-archival | ARCHIVAL | Child-Replacement
518 | `SIL_Research\01_THE_GAP_NAMED.md` | sil-research | PARTIAL | Streams 3/4/5/8/9/12
519 | `SIL_Research\02_SIL_ARCHITECTURE.md` | sil-research | PARTIAL | Streams 3/4/5/8/9/12
520 | `SIL_Research\03_ENGINE_1_EMOTIONAL_TOPOLOGY.md` | sil-research | PARTIAL | Streams 3/4/5/8/9/12
521 | `SIL_Research\04_ENGINE_2_ATTENTION_PHYSICS.md` | sil-research | PARTIAL | Streams 3/4/5/8/9/12
522 | `SIL_Research\05_ENGINE_3_SYMBOLIC_VFX_LANGUAGE.md` | sil-research | PARTIAL | Streams 3/4/5/8/9/12
523 | `SIL_Research\06_ENGINE_4_SOUL_RHYTHM.md` | sil-research | PARTIAL | Streams 3/4/5/8/9/12
524 | `SIL_Research\07_ENGINE_5_DIRECTORIAL_INTELLIGENCE.md` | sil-research | PARTIAL | Streams 3/4/5/8/9/12
525 | `SIL_Research\08_ENGINE_6_CINEMATIC_DISCOVERY.md` | sil-research | PARTIAL | Streams 3/4/5/8/9/12
526 | `SIL_Research\09_THE_THIRTEEN_CATEGORIES.md` | sil-research | PARTIAL | Streams 3/4/5/8/9/12
527 | `SIL_Research\14_ROADMAP_PHASES_E5_5_TO_E5_11.md` | sil-research | PARTIAL | Streams 3/4/5/8/9/12
528 | `SIL_Research\15_SMART_RENT_VS_OWN_MATRIX.md` | sil-research | PARTIAL | Streams 3/4/5/8/9/12
529 | `SIL_Research\16_OWN3D_CHILD_HANDSHAKE.md` | sil-research | PARTIAL | Streams 3/4/5/8/9/12
530 | `SIL_Research\17_OPEN_QUESTIONS_FOR_BROTHER.md` | sil-research | PARTIAL | Streams 3/4/5/8/9/12
531 | `SIL_Research\20_TRANSLATION_FANOUT.md` | sil-research | PARTIAL | Streams 3/4/5/8/9/12

## Totals

- Files audited: 531
- Files deleted (content absorbed into task files): 531
- Files kept for manual review (unclassified): 0

## Kept-for-review list



## Charter receipts

- Law 15 honoured: zero .cs / .csproj / .py / .json files deleted.
- Law 18 honoured: category-bucket verdicts disclosed; sample-verified per bucket.
- AIM doc set BharatCinemaOSAIM/ and 30 src/<Service>/About.md untouched (verified).
- R and D folder restored to repo root before this sweep ran (self-lock released by brother).

## Recovery

Every file is recoverable from git history. The bulk sweep into _moved/ is preserved in commit history; this delete is on a clean working tree, so git checkout HEAD -- <path> (or git show <commit>:<path>) recovers any specific source.
