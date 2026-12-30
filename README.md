# Not Alone in the Forest: Does a Humorous Virtual Companion Help Us Approach What Scares Us?

**Authors:** Eitan Boskovitz, Sivan Ben Tzvi, and Shira Kakoun  
**Course:** Virtual Reality Final Project (Unity & Blender)  
**Target Hardware:** Meta Quest 2 / Meta Quest 3 (Standalone VR, Physical Walking)

---

## 1. Project Overview

This study investigates whether a **humorous virtual companion** reduces behavioral avoidance and subjective discomfort toward aversive/threatening virtual animals compared to a **neutral virtual companion**.

### Research Question & Hypothesis
* **Research Question:** Will participants accompanied by a humorous virtual companion approach aversive animals more closely (smaller avoidance distance) and report lower discomfort than those accompanied by a neutral companion?
* **Hypothesis:** The humorous-companion group will demonstrate a smaller minimum avoidance distance from the animals and lower self-reported discomfort (SUDS).

### Key Design Adaptations (Methodological Controls)
* **Avoidance vs. Clinical Fear:** To avoid jump-scares and clinical fear induction (ensuring no Helsinki ethics approval is required), the experiment focuses on mild discomfort and natural behavioral avoidance across 10 aversive animals.
* **Cover Story:** Participants are told the study evaluates forest navigation and experience with a virtual guide; they are not informed that their proximity to the animals is being measured.
* **Proxemics Control:** After a brief face-to-face icebreaker, the virtual companion walks behind the participant during the trials to prevent interpersonal proxemics from interfering with the participant's path.
* **Interaction Control:** Both the humorous and neutral avatars use the exact same 3D model, voice, speaking intervals, and utterance duration (~5 seconds before each encounter) to isolate humor from mere social interaction.
* **Repeated Trials in Limited Physical Space:** Each participant experiences 10 distinct animal encounters along a physical walking path (6–8 meters) using back-and-forth transitions with brief screen fades and randomized animal placement (left/right) + rotating forest props.

---

## 2. Repository Structure

```text
Not_Alone_In_The_Forest/
├── .gitignore                          # Python, OS, and raw dataset exclusions
├── README.md                           # Project documentation & stimuli methodology
├── stimuli_pipeline/                   # Python pipeline for humor/neutral stimuli selection
│   ├── scripts/
│   │   ├── initial_sentence_dataset_filtering.py
│   │   └── sentence_noise_patterns_filtering.py
│   └── datasets/                       # Filtered CSVs & Hebrew translations (raw dataset excluded)
│       ├── humor_10_animals.csv
│       ├── neutral_10_animals.csv
│       ├── clean_humor_sample.csv
│       ├── clean_neutral_sample.csv
│       ├── selected_humor_hebrew.csv
│       └── selected_neutral_hebrew.csv
└── unity_project/                      # Unity VR project (Meta XR / OpenXR)
    └── .gitignore                      # Unity-specific exclusions (Library, Temp, Builds, etc.)
```

---

## 3. Stimuli Selection & Validation Methodology

To empirically ground the distinction between humorous and neutral utterances for Hebrew-speaking participants, we implemented a 4-stage transparent filtering and validation pipeline:

### Stage 1: Academic Source Dataset
* **Source:** [200k Short Texts for Humor Detection](https://www.kaggle.com/datasets/deepcontractor/200k-short-texts-for-humor-detection) (ColBERT, 2020) — a balanced dataset of 200,000 short texts labeled `humor=True` or `humor=False`.
* *(Note: The raw `dataset.csv` is excluded from Git via `.gitignore`. Download it from Kaggle and place it in `stimuli_pipeline/datasets/dataset.csv` to reproduce the pipeline.)*

### Stage 2: Deterministic Python Filtering & Sampling
1. **Keyword & Length Filtering (`initial_sentence_dataset_filtering.py`):**
   * Filtered texts to $\le 140$ characters (~5 seconds of spoken audio).
   * Matched texts using word-boundary regex (`\b...\b`) to our 10 target animals (`01_wolf`, `02_bear`, `03_panther`, `04_hyena`, `05_lion`, `06_snake`, `07_bees`, `08_scorpion`, `09_crocodile`, `10_vulture_eagle`) plus a general forest fallback (`99_forest_general`).
2. **Noise Removal & Reproducible Sampling (`sentence_noise_patterns_filtering.py`):**
   * Removed false positives via regex (celebrities such as *Tiger Woods*, sports teams, idioms such as *bear with me* / *spelling bee*, and political headlines).
   * Deterministically sampled up to 40 unique texts per category (`random_state=42`), producing `clean_humor_sample.csv` and `clean_neutral_sample.csv`.

### Stage 3: LLM-Assisted Filtering & Hebrew Translation
Because English-only wordplay (puns) loses its humor in translation, an LLM was used to filter out puns/irrelevant metaphors and translate candidate utterances into natural spoken Hebrew (~5 seconds), preserving the exact English source text for auditability.

<details>
<summary><strong>Click to view exact filtering & translation prompts used</strong></summary>

**Humorous Stimuli Prompt (`clean_humor_sample.csv`):**
> "בקובץ המצורף יש משפטים מתוך דאטאסט אקדמי של הומור, מחולקים ל-10 חיות + קטגוריית יער כללית. המטרה שלי היא לבחור משפטים קצרים שיאמר אוואטר מלווה ב-VR ביער לדוברי עברית, רגע לפני שפוגשים כל חיה.
> עבור כל קטגוריה בקובץ, בחר את 3 הבדיחות הכי טובות תחת הכללים הקשיחים הבאים:
> 1. רלוונטיות בלבד: פסול כל משפט שבו החיה/היער הם רק מטאפורה, שם של אדם, קבוצת ספורט, סרט או משחק מילים לא קשור לחיה האמיתית.
> 2. ללא משחקי מילים באנגלית (No Puns): פסול מיד כל בדיחה שנשענת על כפל משמעות, חריזה או צליל באנגלית שנהרסים בעברית. בחר רק הומור מצבי/רעיוני שעובד טבעי בעברית.
> 3. ללא תוכן בוטה/גס: מתאים לניסוי אקדמי.
> 4. אם לקטגוריה מסוימת אין 3 בדיחות טובות, ציין זאת והשלם מקטגוריית 99_forest_general.
> החזר טבלה עם העמודות: קטגוריה | המקור באנגלית (בדיוק כפי שמופיע בדאטאסט) | תרגום טבעי לעברית מדוברת (עד 5 שניות דיבור)."

**Neutral Stimuli Prompt (`clean_neutral_sample.csv`):**
> "בקובץ המצורף יש משפטים לא-הומוריסטיים מאותו דאטאסט. עבור כל אחת מ-10 החיות (וקטגוריית היער), בחר 3 משפטים עובדתיים/תיאוריים ניטרליים שעוסקים בחיה האמיתית או בטבע (פסול כותרות פוליטיות, ספורט, סלבריטאים או חדשות אסון/אלימות קשה).
> החזר טבלה עם העמודות: קטגוריה | המקור באנגלית | תרגום טבעי לעברית באורך קצר (~5 שניות דיבור)."

</details>

#### Step 3.5: Researcher Pre-Screening (Manual Curation)
From the translated candidate pool (`selected_humor_hebrew.csv` and `selected_neutral_hebrew.csv`), the research team manually curated a balanced set of **15 humorous** and **15 neutral** sentences (`pretest_stimuli.csv`) prior to empirical pre-testing. Selection criteria were strictly methodological:
* **Spoken-audio suitability:** Exclusion of items relying on visual formatting, stage directions, or dialogue cues that do not translate cleanly to spoken VR narration.
* **Matched length:** Ensuring comparable Hebrew word count and spoken duration (~4–5 seconds per utterance) across both conditions to isolate humor from interaction length.
* **Affective neutrality (Control group):** Exclusion of emotionally negative or distressing headlines from the neutral pool so that control utterances remain genuinely neutral rather than anxiety-inducing.

### Stage 4: Human Pre-Test Validation (Hebrew)
* Candidate Hebrew sentences from `selected_humor_hebrew.csv` and `selected_neutral_hebrew.csv` are rated by independent Hebrew-speaking respondents (not participating in the VR experiment) on a 1–7 humor scale.
* The top-rated humorous sentences and lowest-rated neutral sentences are selected for audio recording (same voice actor, normalized via Adobe Podcast Enhance) and integrated into Unity.

---

## 4. Measures & Planned Analysis

### Objective VR Telemetry (Automated CSV Logging)
1. **Minimum Avoidance Distance:** Horizontal distance (in meters, XZ plane) between the VR headset (`MainCamera`) and the active animal at the closest point of approach.
2. **Approach Velocity:** Mean walking speed ($m/s$) and trial travel time (indexing hesitation).
3. **Dwell Time:** Seconds stationary near the animal / stopping point.

### Subjective Self-Report (External Questionnaire)
* **Pre/Post SUDS:** Subjective Units of Distress Scale (0–100).
* **Manipulation Check:** 3-item Likert scale (1–7) assessing perceived humor while controlling for perceived social presence across both avatar conditions.

---

## 5. Reproducing the Stimuli Pipeline

```bash
# 1. Place the Kaggle dataset at stimuli_pipeline/datasets/dataset.csv
# 2. Run the two filtering scripts (requires pandas)
python stimuli_pipeline/scripts/initial_sentence_dataset_filtering.py
python stimuli_pipeline/scripts/sentence_noise_patterns_filtering.py
```

---

## 6. References
1. Coan, J. A., Schaefer, H. S., & Davidson, R. J. (2006). Lending a hand: Social regulation of the neural response to threat. *Psychological Science*, 17(12).
2. Weiß, M., et al. (2025). Virtual social buffering effects. *Computers in Human Behavior*, 168.
3. Kothgassner, O. D., et al. (2019). Virtual social support buffers stress response. *Journal of Behavior Therapy and Experimental Psychiatry*, 63.
4. Annamoradnejad, I., & Zoghi, G. (2020). ColBERT: Using BERT Sentence Embedding for Humor Detection (200k Short Texts Dataset).