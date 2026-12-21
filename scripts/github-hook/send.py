#!/usr/bin/env -S uv run --script
# /// script
# requires-python = ">=3.9"
# dependencies = []
# ///
"""Sign and post a sample GitHub webhook delivery at a local TCMS stack (plan 038).

Stands in for GitHub: nothing here needs an account or the network beyond the stack itself.
Standard library only. Run it with uv:

    uv run scripts/github-hook/send.py --url http://localhost:8080/api/v1/hooks/github/<id> \
        --secret <the secret shown once on Connect> --event ping --repo acme/yard

    uv run scripts/github-hook/send.py --url ... --secret ... --number 12 \
        --title "ACME-124 fix the login" --branch acme-124-fix-login
    uv run scripts/github-hook/send.py --url ... --secret ... --number 12 --action closed --merged \
        --title "ACME-124 fix the login" --branch acme-124-fix-login

The address and the secret are what Settings -> Repositories shows when a Manager connects a repository.
A delivery moves a card within the outbox interval (one minute by default), not at once.
Only the fields the receiver reads are sent. --dry-run prints the signed request and posts nothing.
Exit status: 0 when the answer is 2xx, 1 for any other answer, 2 for a usage error or no answer at all.
"""

import argparse
import datetime
import hashlib
import hmac
import json
import sys
import urllib.error
import urllib.request

ACTIONS = ("opened", "reopened", "edited", "ready_for_review", "converted_to_draft", "closed")


def stamp(value):
    if value:
        return value
    return datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def pull_request_body(args):
    repo = args.repo
    head_repo = args.head_repo or repo
    return {
        "action": args.action,
        "number": args.number,
        "pull_request": {
            "html_url": args.pr_url or "https://github.com/%s/pull/%d" % (repo, args.number),
            "title": args.title,
            "body": args.description,
            "state": "closed" if args.action == "closed" or args.merged else "open",
            "draft": args.draft,
            "merged": args.merged,
            "updated_at": stamp(args.updated_at),
            "user": {"login": args.author},
            "head": {"ref": args.branch, "repo": None if args.deleted_fork else {"full_name": head_repo}},
            "base": {"ref": args.base, "repo": {"full_name": repo}},
        },
        "repository": {"full_name": repo},
    }


def ping_body(args):
    return {"zen": "Keep it logically awesome.", "repository": {"full_name": args.repo}}


def signature(secret, body):
    return "sha256=" + hmac.new(secret.encode("utf-8"), body, hashlib.sha256).hexdigest()


def parser():
    p = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    p.add_argument("--url", required=True, help="the hook address Connect shows")
    p.add_argument("--secret", required=True, help="the secret Connect shows, once")
    p.add_argument("--event", default="pull_request", help="X-GitHub-Event: pull_request (default) or ping")
    p.add_argument("--action", default="opened", choices=ACTIONS, help="the pull_request action (default opened)")
    p.add_argument("--repo", default="acme/yard", help="owner/name as GitHub would say it")
    p.add_argument("--number", type=int, default=1, help="the pull request number")
    p.add_argument("--title", default="Change", help="the title: name an issue key here to deliver it")
    p.add_argument("--branch", default="work", help="the head branch: a name like acme-124-fix-login delivers ACME-124")
    p.add_argument("--base", default="main", help="the branch it merges into; the repository's default branch counts")
    p.add_argument("--description", default=None, help="the description: 'Closes ACME-124' delivers, a bare key mentions")
    p.add_argument("--author", default="octocat", help="the author's login")
    p.add_argument("--draft", action="store_true", help="a draft pull request")
    p.add_argument("--merged", action="store_true", help="merged (use with --action closed)")
    p.add_argument("--head-repo", default=None, help="the head repository, when it is a fork's")
    p.add_argument("--deleted-fork", action="store_true", help="the head repository was deleted (reads as a fork)")
    p.add_argument("--pr-url", default=None, help="override the pull request address")
    p.add_argument("--updated-at", default=None, help="updated_at, like 2026-12-21T09:05:00Z (default now)")
    p.add_argument("--content-type", default="application/json", help="Content-Type (default application/json)")
    p.add_argument("--bad-signature", action="store_true", help="send a signature made with another secret")
    p.add_argument("--no-signature", action="store_true", help="send no X-Hub-Signature-256")
    p.add_argument("--dry-run", action="store_true", help="print the request, post nothing")
    return p


def main(argv):
    args = parser().parse_args(argv)
    if args.merged and args.action != "closed":
        print("--merged only makes sense with --action closed", file=sys.stderr)
        return 2
    payload = ping_body(args) if args.event == "ping" else pull_request_body(args)
    body = json.dumps(payload, separators=(",", ":")).encode("utf-8")
    headers = {"Content-Type": args.content_type, "X-GitHub-Event": args.event, "User-Agent": "tcms-github-hook-sender"}
    if not args.no_signature:
        headers["X-Hub-Signature-256"] = signature("not the secret" if args.bad_signature else args.secret, body)
    if args.dry_run:
        print("POST " + args.url)
        for name, value in headers.items():
            print("%s: %s" % (name, value))
        print()
        print(body.decode("utf-8"))
        return 0
    request = urllib.request.Request(args.url, data=body, headers=headers, method="POST")
    try:
        with urllib.request.urlopen(request, timeout=30) as response:
            status, answer = response.status, response.read().decode("utf-8", "replace")
    except urllib.error.HTTPError as refusal:
        status, answer = refusal.code, refusal.read().decode("utf-8", "replace")
    except urllib.error.URLError as unreachable:
        print("no answer from %s: %s" % (args.url.split("/api/")[0], unreachable.reason), file=sys.stderr)
        return 2
    print("HTTP %d %s" % (status, answer))
    return 0 if 200 <= status < 300 else 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
