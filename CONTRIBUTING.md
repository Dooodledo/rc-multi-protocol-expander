# Contributing

Bug reports are welcome. Please include board, receiver, protocol, firmware version and the log from the Firmware tab.

## Changing the code

- **App:** German texts are the keys. Every new text needs an English entry in the table in class `L`. The code must stay C# 5, so that the compiler included in Windows can build it.
- **Firmware:** when the version changes, update the `PING` reply in the sketch, `CurrentFirmware` and the visible version texts in the app, and the name of the `.hex` file in `Build_EXE.bat` and `.github/workflows/build.yml`.
- Replace the `.hex` file in the main folder with the one from the build, so that `Build_EXE.bat` uses the new firmware.

## Making a release

On GitHub, choose **Releases → Draft a new release**, create a tag that starts with `v`, for example `v3.7`, and publish. GitHub Actions then builds firmware and app and attaches `RC_Expander_Configurator.exe` and the build guide after a few minutes.

If you push the tag with git instead, the workflow creates a **draft** release for you to test and publish.
