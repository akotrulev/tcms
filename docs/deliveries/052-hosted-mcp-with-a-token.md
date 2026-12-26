# What was delivered — Connect an AI app with a token, from any network

Anyone holding a valid token can point their own AI app at the product's address followed by /mcp and work, with nothing to install.

The tools service that answers there was switched on at the lab installation on 2026-12-26, and the owner's token connects to it. Later that day it was updated to this version and took the edge settings kept with the source. It asks an app to start a forgotten connection again; an app doing so there was not tried.

## New — what people can do now

| Criterion | Who | What they can do now | Read more |
|---|---|---|---|
| — | Anyone with a valid token | Connect their own AI app at the address, from any network that reaches the product: with an assistant's token, one from **API tokens** or a CI credential | [Connect an AI assistant](../business-model/areas/identity-access.md#connect-an-ai-assistant) |
| — | Anyone already connected | After an update or 30 unused minutes, have the app asked to start a new connection. Claude Code 2.1.358 did so by itself against a stand-in for the product; other apps were not tried | [Connect an AI assistant](../business-model/areas/identity-access.md#connect-an-ai-assistant) |
| — | Operators | Keep token connections working when AI is switched on: the same address then also takes a sign-in from an app that sends no token | [Connect an outside app](../business-model/areas/connect-ai.md#connect-an-outside-app) |

## Changed — what works differently

This reverses the line "The address outside apps use" in the [Connect AI delivery note](039-connect-ai.md), which stays as it was written.

| What | Before | Now | Who notices |
|---|---|---|---|
| The address outside apps use | It belonged to the assistant service, which signs people in; a pasted token was not accepted there | A request with a product token goes to the tools service; where AI is on, every other request goes to the assistant service and its sign-in | Anyone using a token over that address, operators |
| A connection the product has forgotten | The request in hand was refused, and the app was not told to start a new connection | The app is told to start a new one | Anyone connected with a token |
| Switching AI off again | The documented steps removed the tools service with the assistant service | The tools service stays, so tokens keep working | Operators |

## Not delivered

| Criterion | What was planned | What the product does today |
|---|---|---|
| — | A check from a phone on another network | The owner's connection was made from the development computer only |

## Before anyone outside the team is told

| Check | State |
|---|---|
| The lab installation asks an app to start a forgotten connection again | Confirmed on 2026-12-26 over the public address; no app was watched reconnecting there |
| An AI app other than Claude Code reconnects by itself | Not tried. The client in the standard toolkit for building such apps reports the refusal and does not reconnect |
| A browser sign-in and a token at the same address on a running installation | Not tried; AI is off on the lab, so the sign-in is off there. The routing was tried with stand-ins |

## Known limits

| Limit | What it means |
|---|---|
| A token that can see more than one project | The app acts in none of them; connect one for a single project |
| An expired assistant | The assistants screen still reads "Active" or "Never used" |
| Deleting through this address | The app must ask you to confirm; an app that cannot ask is refused |
| Read only | The read-only choice belongs to a sign-in; a pasted token has its full reach |

## Questions this raised

2 new questions for the product owner — in [Identity & Access](../business-model/areas/identity-access.md#open-questions).

## About this document

**Delivered:** 2026-12-26
**Describes:** the product as it was on 2026-12-26

<!-- delivery · plan: 052 · source: documenter @ 97d662e7 · audience: shareable -->
