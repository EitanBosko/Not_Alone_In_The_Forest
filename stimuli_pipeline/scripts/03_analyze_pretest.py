import re
from difflib import SequenceMatcher
from pathlib import Path
import pandas as pd
from scipy import stats

DATA_DIR = Path(__file__).resolve().parent.parent / "datasets"
STIMULI_CSV = DATA_DIR / "pretest_stimuli.csv"
RESPONSES_XLSX = DATA_DIR / "pretest_responses.xlsx"
OUTPUT_CSV = DATA_DIR / "pretest_stimuli_scored.csv"

def normalize_text(text: str) -> str:
    cleaned = re.sub(r"[^\w\s]", "", str(text))
    return " ".join(cleaned.split())

def main():
    stim_df = pd.read_csv(STIMULI_CSV)
    resp_df = pd.read_excel(RESPONSES_XLSX, sheet_name=0)

    q_cols = [c for c in resp_df.columns if str(c).strip().lower() != "timestamp"]
    resp_df = resp_df.dropna(how="all", subset=q_cols).copy()
    print(f"Valid respondents: N = {len(resp_df)}")

    # Match each stimulus 1-to-1 to its Google Forms column
    norm_cols = {c: normalize_text(c) for c in q_cols}
    col_map = {}
    for _, row in stim_df.iterrows():
        target = normalize_text(row["hebrew_text"])
        best_col = max(q_cols, key=lambda c: SequenceMatcher(None, target, norm_cols[c]).ratio())
        ratio = SequenceMatcher(None, target, norm_cols[best_col]).ratio()
        if ratio < 0.75:
            raise ValueError(f"Low match ({ratio:.2f}) for {row['id']}: {row['hebrew_text']}")
        col_map[row["id"]] = best_col

    if len(set(col_map.values())) != len(stim_df):
        raise ValueError("Duplicate column match detected; check stimulus texts.")

    stim_df["n_ratings"] = stim_df["id"].map(lambda i: int(resp_df[col_map[i]].notna().sum()))
    stim_df["pretest_mean"] = stim_df["id"].map(lambda i: round(float(resp_df[col_map[i]].dropna().mean()), 2))
    stim_df["pretest_std"] = stim_df["id"].map(lambda i: round(float(resp_df[col_map[i]].dropna().std(ddof=1)), 2))

    # Select top 10 humorous and 10 lowest-rated neutral items
    top_humor_ids = set(
        stim_df[stim_df["condition"] == "humor"]
        .sort_values(["pretest_mean", "pretest_std"], ascending=[False, True])
        .head(10)["id"]
    )
    top_neutral_ids = set(
        stim_df[stim_df["condition"] == "neutral"]
        .sort_values(["pretest_mean", "pretest_std"], ascending=[True, True])
        .head(10)["id"]
    )
    stim_df["used_in_vr"] = stim_df["id"].isin(top_humor_ids | top_neutral_ids)

    # Mann-Whitney U test (one-sided: humor > neutral)
    for label, sub in [("All items", stim_df), ("Selected VR set (10 vs 10)", stim_df[stim_df["used_in_vr"]])]:
        h = sub[sub["condition"] == "humor"]["pretest_mean"]
        n = sub[sub["condition"] == "neutral"]["pretest_mean"]
        u_stat, p_val = stats.mannwhitneyu(h, n, alternative="greater")
        print(
            f"\n[{label}]\n"
            f"  Humor   (k={len(h)}): M={h.mean():.2f}, SD={h.std(ddof=1):.2f}, Mdn={h.median():.2f}\n"
            f"  Neutral (k={len(n)}): M={n.mean():.2f}, SD={n.std(ddof=1):.2f}, Mdn={n.median():.2f}\n"
            f"  Mann-Whitney U = {u_stat:.1f}, one-sided p = {p_val:.6f}"
        )

    print("\n--- Humor items ranked (* = selected for VR) ---")
    for _, r in stim_df[stim_df["condition"] == "humor"].sort_values("pretest_mean", ascending=False).iterrows():
        mark = "*" if r["used_in_vr"] else " "
        print(f" {mark} {r['id']} ({r['animal']:16s}): M={r['pretest_mean']:.2f} (SD={r['pretest_std']:.2f}) | {r['hebrew_text']}")

    stim_df.to_csv(OUTPUT_CSV, index=False, encoding="utf-8-sig")
    print(f"\nSaved: {OUTPUT_CSV}")

if __name__ == "__main__":
    main()