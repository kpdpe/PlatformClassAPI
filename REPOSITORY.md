# Class API repository

This root repository contains 19 Lambda projects and ClassAPIService/ClassService.csproj. The root ClassAPIService.sln includes these projects and their seven direct shared PlatformLibrary dependencies. Keep PlatformLibrary checked out beside PlatformClassAPI.

## Build and deployment

- Build: `build-all-lambdas.bat Release`
- Deploy: `deploy-all-lambdas.bat development Release` (optional third argument: AWS profile).

Deployment builds the solution once and fingerprints working source plus PlatformLibrary. It supports a repository without an initial commit. Lambda settings and application code are preserved.

## Consolidation

Old child Git metadata, nested service/library copies, and child solutions are preserved under `_git_metadata_backup/alignment-*`. Original root solution and batch files are backed up there too. Backups are excluded from Git and project compilation. Old histories remain in the backup and are not imported into the root repository.

Changed configuration: all 20 active project files (backup/build-output exclusions), ClassAPIService.sln, build-all-lambdas.bat, deploy-all-lambdas.bat, .gitignore, and this document.

GitHub: https://github.com/scanpay-io/PlatformClassAPI (private).

No builds, compilation tests, AWS deployment, commits, or pushes were performed during alignment.
