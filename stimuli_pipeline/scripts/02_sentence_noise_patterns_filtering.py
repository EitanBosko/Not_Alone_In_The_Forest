import pandas as pd
import re
from pathlib import Path

# Resolve path to stimuli_pipeline/datasets regardless of working directory
DATA_DIR = Path(__file__).resolve().parent.parent / "datasets"
DATA_DIR.mkdir(parents=True, exist_ok=True)

# Noise patterns using non-capturing groups (?:...) to avoid pandas regex warnings
NOISE_PATTERNS = [
    # People & pop culture
    r"\b(?:tiger|tyler|james|natalie)\s+woods?\b",
    r"\b(?:black|pink)\s+panther\b",
    r"\blion\s+king\b",
    r"\bwolf\s+of\s+wall\s+street\b",
    r"\bbee\s+gees\b",
    r"\bqueen\s+bee\b",
    r"\bsee\s+you\s+later\s+alligator\b",
    # Sports teams (NFL / NBA / NHL / Soccer)
    r"\b(?:chicago|baylor)\s+bears?\b",
    r"\bdetroit\s+lions?\b",
    r"\b(?:carolina|florida)\s+panthers?\b",
    r"\bphiladelphia\s+eagles?\b",
    r"\bminnesota\s+timberwolves\b",
    r"\b(?:nfl|nba|nhl|mlb|ncaa|quarterback|touchdown|playoffs|coach|draft)\b",
    # Common idioms & non-animal uses
    r"\b(?:can't|cannot|couldn't|hard\s+to|unable\s+to)\s+bear\b",
    r"\bbear\s+(?:with|in\s+mind|arms|witness|fruit|market|the\s+brunt)\b",
    r"\b(?:teddy|gummy|care)\s+bear\b",
    r"\bspelling\s+bee\b",
    r"\bout\s+of\s+the\s+woods\b",
    r"\bsnake\s+oil\b",
    r"\blion'?s\s+share\b",
    r"\beagle\s+eye\b",
    r"\bwearing\s+crocs\b",
    r"\b(?:trump|biden|obama|clinton|senate|congress|election|stock\s+market)\b",
]

noise_regex = re.compile("|".join(NOISE_PATTERNS), re.IGNORECASE)

def clean_and_sample(input_csv, output_csv, max_per_animal=40):
    df = pd.read_csv(input_csv)
    df["text"] = df["text"].astype(str).str.strip()

    # Drop duplicates and rows matching noise patterns
    df = df.drop_duplicates(subset=["text"])
    df = df[~df["text"].str.contains(noise_regex, na=False)]

    # Deterministically shuffle and take up to max_per_animal rows per category
    sampled = (
        df.sample(frac=1, random_state=42)
        .groupby("animal")
        .head(max_per_animal)
        .sort_values("animal")
    )

    sampled.to_csv(output_csv, index=False, encoding="utf-8-sig")
    print(f"{output_csv}: reduced to {len(sampled)} rows.")
    print(sampled["animal"].value_counts().sort_index(), "\n")

clean_and_sample(DATA_DIR / "humor_10_animals.csv", DATA_DIR / "clean_humor_sample.csv", max_per_animal=40)
clean_and_sample(DATA_DIR / "neutral_10_animals.csv", DATA_DIR / "clean_neutral_sample.csv", max_per_animal=40)