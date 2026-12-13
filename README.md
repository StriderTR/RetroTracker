# Retro Tracker

**Simple Retro Hardware and Games Collection Tracking**

A small, portable Windows program for keeping track of a collection of retro computers, consoles and games.

<p align="center"><img src="https://stridertr.github.io/ClassicGeekSoftware/retro-tracker.jpg" alt="Retro Tracker screenshot"></p>

## Download

**[Get the latest release](https://github.com/StriderTR/RetroTracker/releases/latest)**

Please see the PDF manual for detailed instructions.

## Features

- Track title, system, publisher, developer, category, release date, condition, quantity and storage location
- Record purchase and sale dates, values and locations
- Attach pictures, and rotate, crop, resize and tag them with the built-in Quick Edit
- Notes with a spell checker and your own saved Quick Notes phrases
- Search all fields or one field, and sort by clicking a column
- Export to CSV, plus backup and restore
- Optional Dark Mode

## Requirements

- Windows 10 or 11
- Microsoft .NET Framework 4.5 or later, which is included with Windows 10 and 11
- A folder you can write to, such as one inside Documents (not Program Files)

## Getting started

There is nothing to install. Put `RetroTracker.exe` in its own folder and double-click it. The program creates a `data` folder beside itself.

The program is not digitally signed, so Windows may show a security warning. Only run a copy that you got from a source you trust.

## Your data

Everything stays on your PC in the `data` folder. Nothing is encrypted, so don't store passwords, payment card numbers or other sensitive information. Make your own backups regularly.

## Building from source

1. Extract all the source files into one folder.
2. Double-click `Build.bat` and wait for the Success message.
3. Run `RetroTracker.exe`.

It uses the C# compiler included with the .NET Framework, so no Visual Studio or add-on packages are needed. That compiler supports C# 5 and earlier.

| File | Purpose |
|---|---|
| `RetroTracker.cs` | Main program |
| `SpellCheck.cs` | Spell checker |
| `Theme.cs` | Dark Mode code and colors |
| `QuickNotes.cs` | Saved phrases for the Notes box |
| `QuickEdit.cs` | Built-in picture editor |
| `words.txt` | Spelling word list |

## Credits

Created by **The Classic Geek** using Claude (Claude Sonnet 5.5), 2026.

Visit [The Classic Geek blog](https://theclassicgeek.blogspot.com) and the [Software Repository](https://stridertr.github.io/ClassicGeekSoftware/).

## License

The program is 100% freeware, and its source code and original materials are released under the MIT License (see `LICENSE.txt`).

The spelling word list is not covered by the MIT License. It is a modified version of the SCOWL American English dictionary, and its notices are in `DICTIONARY-LICENSE.txt`.
