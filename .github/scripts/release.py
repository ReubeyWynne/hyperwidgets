"""Plan a release from the checked-out tree without making network changes."""
import os
from pathlib import Path
import re
import subprocess
import xml.etree.ElementTree as ET


def git(*args):
    return subprocess.check_output(["git", *args], text=True).strip()


def version_at(ref):
    root = ET.fromstring(git("show", f"{ref}:Directory.Build.props"))
    versions = root.findall("./PropertyGroup/Version")
    if len(versions) != 1 or not versions[0].text:
        raise ValueError(f"Expected one Version in {ref}:Directory.Build.props")
    return versions[0].text


def order(version):
    # Compare numeric components numerically, including preview.10 after preview.9.
    number = r"(0|[1-9][0-9]*)"
    match = re.fullmatch(rf"{number}\.{number}\.{number}(?:-(preview|rc)\.{number})?", version)
    if not match:
        raise ValueError(f"Unsupported package version: {version}")
    major, minor, patch, stage, serial = match.groups()
    return int(major), int(minor), int(patch), {"preview": 0, "rc": 1, None: 2}[stage], int(serial or 0)


def plan(current, previous, requested, tags, sha):
    key = order(current)
    if requested is not None:
        if requested != current:
            raise ValueError("The manual version must match the selected commit")
    elif current == previous:
        return False
    elif key <= order(previous):
        raise ValueError("Version must increase")

    for tag, commit in tags.items():
        # The second historical preview predates the dotted naming convention.
        version = "0.1.0-preview.2" if tag == "v0.1.0-preview2" else tag[1:]
        if key < order(version):
            raise ValueError(f"Release would go backwards from {tag}")
        if key == order(version) and commit != sha:
            raise ValueError(f"{tag} already belongs to a different commit")
    return True


def main():
    current = version_at("HEAD")
    sha = git("rev-parse", "HEAD")
    requested = os.environ.get("REQUESTED_VERSION") if os.environ["GITHUB_EVENT_NAME"] == "workflow_dispatch" else None
    previous = None if requested is not None else version_at(os.environ["BEFORE"])
    tags = {tag: git("rev-list", "-1", tag) for tag in git("tag", "--list", "v[0-9]*").splitlines()}
    publish = plan(current, previous, requested, tags, sha)
    if publish and not Path(f"releases/{current}.md").is_file():
        raise ValueError(f"Add releases/{current}.md before increasing Version")
    with open(os.environ["GITHUB_OUTPUT"], "a") as output:
        print(f"version={current}", file=output)
        print(f"publish={str(publish).lower()}", file=output)
    print(f"{current}: {'release candidate' if publish else 'unchanged'}")


if __name__ == "__main__":
    main()
