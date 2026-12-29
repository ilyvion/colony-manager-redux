#!/usr/bin/env python3
"""Update the filename and copyright years in the headers of *.cs files based on git history.

Works on the git repository of the current directory:

    // Foo.cs
    // Copyright (c) 2013–2015, 2017, 2019–2020 Alexander Krivács Schrøder

The years are those in which AUTHOR committed changes to the file, renames followed. A file that only
others have commits to gets no copyright line, and an existing one is left as it is. Copyright lines
that name others are neither added nor changed.

Usage: update_headers.py [--apply] [--update-missing]
- --apply: Write the changes. Without it, they are only listed.
- --update-missing: Also add the filename and the copyright line to files that lack them.
"""
import os
import re
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor
from datetime import date

REPO_ROOT = subprocess.run(
    ["git", "rev-parse", "--show-toplevel"], capture_output=True, text=True, check=True
).stdout.strip()

FILENAME_RE = re.compile(r"^// (.+\.cs)$")
COPYRIGHT_RE = re.compile(
    r"^(// Copyright \(c\) )(\d{4}(?:(?:[–-]|, ?)\d{4})*)( Alexander Krivács Schrøder)$"
)
AUTHOR = "Alexander Krivács Schrøder <alexschrod@gmail.com>"

DRY_RUN = "--apply" not in sys.argv
UPDATE_MISSING = "--update-missing" in sys.argv


def git_commit_years(path: str, *options: str) -> set[int]:
    # Not with --reverse: git then stops following the file at its last rename.
    result = subprocess.run(
        ["git", "log", "--follow", *options, "--format=%cd", "--date=format:%Y", "--", path],
        cwd=REPO_ROOT,
        capture_output=True,
        text=True,
        check=True,
    )
    return {int(year) for year in result.stdout.split()}


def modified_years(path: str) -> set[int]:
    """The years of AUTHOR's commits to the file: none if only others have any, this year if nobody has."""
    years = git_commit_years(path, "--fixed-strings", f"--author={AUTHOR}")
    if years or git_commit_years(path):
        return years
    return {date.today().year}


def format_years(years: set[int]) -> str:
    """Groups consecutive years: 2010–2013, 2016, 2018–2020."""
    ranges: list[list[int]] = []
    for year in sorted(years):
        if ranges and year == ranges[-1][1] + 1:
            ranges[-1][1] = year
        else:
            ranges.append([year, year])
    return ", ".join(str(a) if a == b else f"{a}–{b}" for a, b in ranges)


def find_cs_files():
    for dirpath, dirnames, filenames in os.walk(REPO_ROOT):
        dirnames[:] = [d for d in dirnames if d not in ("obj", "bin", ".git")]
        for name in filenames:
            if name.endswith(".cs"):
                yield os.path.join(dirpath, name)


def process_file(path: str, years: str) -> tuple[list[str], bool, bool]:
    """Returns (change descriptions, has_filename_header, has_copyright_line)."""
    rel = os.path.relpath(path, REPO_ROOT)
    changes = []

    with open(path, "rb") as f:
        has_bom = f.read(3) == b"\xef\xbb\xbf"
    with open(path, "r", encoding="utf-8-sig", newline="") as f:
        lines = f.read().splitlines(keepends=True)
    if not lines:
        return [], False, False

    expected_name = os.path.basename(path)
    first_line = lines[0].rstrip("\r\n")
    eol = lines[0][len(first_line):] or "\n"

    filename_match = FILENAME_RE.match(first_line)
    has_filename_header = filename_match is not None
    if filename_match and filename_match.group(1) != expected_name:
        lines[0] = f"// {expected_name}{eol}"
        changes.append(f"filename: {filename_match.group(1)} -> {expected_name}")

    has_copyright_line = False
    header_end = 0
    while header_end < len(lines) and lines[header_end].startswith("//"):
        stripped = lines[header_end].rstrip("\r\n")
        m = COPYRIGHT_RE.match(stripped)
        if m:
            has_copyright_line = True
            prefix, old_years, suffix = m.groups()
            if years and old_years != years:
                lines[header_end] = f"{prefix}{years}{suffix}{lines[header_end][len(stripped):]}"
                changes.append(f"copyright: {old_years} -> {years}")
            break
        header_end += 1

    if UPDATE_MISSING:
        filename_line = f"// {expected_name}{eol}"
        copyright_line = f"// Copyright (c) {years} Alexander Krivács Schrøder{eol}"
        if not has_filename_header and not has_copyright_line and years:
            lines = [filename_line, copyright_line, eol] + lines
            changes.append(f"added header: filename + copyright ({years})")
        elif not has_filename_header:
            # Directly above an existing comment block, else separated from the code.
            lines[:0] = [filename_line] if header_end or has_copyright_line else [filename_line, eol]
            changes.append("added filename line")
        elif not has_copyright_line and years:
            lines.insert(header_end, copyright_line)
            changes.append(f"added copyright line ({years})")
        has_filename_header = True
        has_copyright_line = has_copyright_line or bool(years)

    if changes and not DRY_RUN:
        with open(path, "w", encoding="utf-8-sig" if has_bom else "utf-8", newline="") as f:
            f.write("".join(lines))

    return [f"{rel}: {c}" for c in changes], has_filename_header, has_copyright_line


def main():
    all_changes = []
    no_filename_header = []
    no_copyright_line = []
    paths = sorted(find_cs_files())
    with ThreadPoolExecutor() as executor:
        years = list(executor.map(lambda path: format_years(modified_years(path)), paths))
    for path, path_years in zip(paths, years):
        rel = os.path.relpath(path, REPO_ROOT)
        changes, has_filename_header, has_copyright_line = process_file(path, path_years)
        all_changes.extend(changes)
        if not has_filename_header:
            no_filename_header.append(rel)
        if not has_copyright_line:
            no_copyright_line.append(rel)

    for line in all_changes:
        print(line)
    print(f"\n{len(all_changes)} change(s) across files. Mode: {'DRY RUN' if DRY_RUN else 'APPLIED'}")

    if no_filename_header:
        print(f"\n{len(no_filename_header)} file(s) with no `// <name>.cs` line 1 (--update-missing adds it):")
        for rel in no_filename_header:
            print(f"  {rel}")

    if no_copyright_line:
        print(f"\n{len(no_copyright_line)} file(s) with no Schrøder copyright line in the header (--update-missing adds it if {AUTHOR} has commits to the file):")
        for rel in no_copyright_line:
            print(f"  {rel}")


if __name__ == "__main__":
    main()
