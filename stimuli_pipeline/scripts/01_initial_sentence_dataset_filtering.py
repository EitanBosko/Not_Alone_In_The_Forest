import pandas as pd
import re
from pathlib import Path

# Resolve path to stimuli_pipeline/datasets regardless of working directory
DATA_DIR = Path(__file__).resolve().parent.parent / "datasets"
DATA_DIR.mkdir(parents=True, exist_ok=True)

# Load the dataset (200k Short Texts for Humor Detection)
df = pd.read_csv(DATA_DIR / "dataset.csv")
df["text"] = df["text"].astype(str)

# Map the 10 selected animals + general forest fallback keywords
animal_keywords = {
    "01_wolf": ["wolf", "wolves"],
    "02_bear": ["bear", "grizzly"],
    "03_panther": ["panther", "leopard", "jaguar", "cougar"],
    "04_hyena": ["hyena"],
    "05_lion": ["lion"],
    "06_snake": ["snake", "rattlesnake", "viper", "cobra", "python"],
    "07_bees": ["bee", "wasp", "hornet", "beehive", "swarm"],
    "08_scorpion": ["scorpion"],
    "09_crocodile": ["crocodile", "alligator", "gator", "croc"],
    "10_vulture_eagle": ["vulture", "eagle"],
    "99_forest_general": ["forest", "woods", "jungle", "hiking", "camping"]
}

# Compile word-boundary regex patterns (including basic 's' plurals)
compiled = {
    animal: re.compile(r"\b(" + "|".join(words) + r")s?\b", re.IGNORECASE)
    for animal, words in animal_keywords.items()
}

def match_animal(text):
    for animal, regex in compiled.items():
        if regex.search(text):
            return animal
    return None

# Filter for short texts (~5 seconds spoken) and assign animal categories
short_df = df[df["text"].str.len() <= 140].copy()
short_df["animal"] = short_df["text"].apply(match_animal)
filtered = short_df[short_df["animal"].notna()]

# Split into humorous and neutral subsets, sorted by animal
humor_df = filtered[filtered["humor"] == True].sort_values("animal")
neutral_df = filtered[filtered["humor"] == False].sort_values("animal")

# Export to CSV with utf-8-sig for clean Excel / Google Sheets compatibility
humor_df[["animal", "text"]].to_csv(DATA_DIR / "humor_10_animals.csv", index=False, encoding="utf-8-sig")
neutral_df[["animal", "text"]].to_csv(DATA_DIR / "neutral_10_animals.csv", index=False, encoding="utf-8-sig")

print("--- Humorous texts found per animal ---")
print(humor_df["animal"].value_counts().sort_index())
print("\n--- Neutral texts found per animal ---")
print(neutral_df["animal"].value_counts().sort_index())