/**
 * Build step behind the dialog "Über RunnersDesk" of both web apps: version, address of the source code, licence text
 * and the list of the delivered libraries with their licences. Everything comes from files that a normal build already
 * has, so it works without internet and needs no further package.
 *
 * Both vite.config.ts files use it. It imports only Node modules, because no node_modules folder is above this one.
 */
import { execFileSync } from 'node:child_process'
import { existsSync, readdirSync, readFileSync } from 'node:fs'
import { basename, join } from 'node:path'

/** Root folder of the repository. */
const repository = join(import.meta.dirname, '..', '..')

/** Name of the licence of RunnersDesk below the address of the app. */
const licenseFile = 'license.txt'
/** Name of the list of libraries below the address of the app. */
const librariesFile = 'libraries.json'
/** The names of both files, for the service worker that has to keep them. */
export const aboutFileNames = [licenseFile, librariesFile]

/** A delivered library. */
export interface Library {
  /** Name of the package. */
  name: string
  /** Version of the package. */
  version: string
  /** SPDX identifier such as `MIT`. */
  license: string
  /** Copyright notice, licence text and notices, in the order in which people should read them. */
  texts: string[]
}

/** Content of `libraries.json`. Many libraries share a text, above all the long Apache licence, so each is there once. */
export interface LibraryList {
  /** All texts. */
  texts: string[]
  /** The libraries by name; `texts` holds positions in the list of texts. */
  libraries: (Omit<Library, 'texts'> & { texts: number[] })[]
}

/** Text of a file without the differences between operating systems. */
const readText = (file: string): string => readFileSync(file, 'utf8').replace(/^\uFEFF/, '').replaceAll('\r\n', '\n').trim()

/**
 * Reads a property of Directory.Build.props, the only source for the version (ADR 0023) and the address of the source code.
 * @param props Content of the file.
 * @param name Name of the property.
 * @returns The value, or undefined if the property is missing or empty.
 */
function property(props: string, name: string): string | undefined {
  return new RegExp(`<${name}>\\s*([^<\\s]+)`).exec(props)?.[1]
}

/**
 * The version of all parts of RunnersDesk.
 * @param props Content of Directory.Build.props.
 */
export function readVersion(props: string): string {
  const prefix = property(props, 'VersionPrefix')
  if (!prefix) throw new Error('VersionPrefix is missing in Directory.Build.props')
  const suffix = property(props, 'VersionSuffix')
  return suffix ? `${prefix}-${suffix}` : prefix
}

/**
 * The address of the source code of this build.
 * @param props Content of Directory.Build.props.
 * @param ref Tag or commit, see {@link sourceRef}.
 */
export function sourceUrl(props: string, ref: string): string {
  const url = property(props, 'SourceCodeUrl')
  if (!url) throw new Error('SourceCodeUrl is missing in Directory.Build.props')
  return url.replace('{ref}', ref)
}

/**
 * The tag or commit that holds the source code of this build.
 * @param version The version of this build.
 * @param env Environment variables; tests pass their own.
 * @param head Asks Git for the current commit; tests pass their own.
 * @remarks
 * A release is built before its tag exists (ADR 0034), so only CI knows that a build becomes one. It then sets `SOURCE_REF`
 * to the version, which is the name of the tag. Every other build still carries the version of the last or the next
 * release, whose tag would lead to different code or to nothing; only the commit is right for it. Without Git the files
 * most likely come from the archive of a release, so the version is the best guess.
 */
export function sourceRef(version: string, env: NodeJS.ProcessEnv = process.env, head: () => string = currentCommit): string {
  if (env.SOURCE_REF) return env.SOURCE_REF
  try {
    return head()
  } catch {
    return version
  }
}

/** The commit that is checked out. Throws without Git or outside a repository. */
function currentCommit(): string {
  return execFileSync('git', ['rev-parse', 'HEAD'], { cwd: repository, encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] }).trim()
}

/** Files that hold a licence or the notices of third parties. Only plain text; anything else could not be shown. */
const noticeFile = /^(licen[cs]e|copying|notice|third-?party-?notices?)(\.(txt|md))?$/i

/**
 * The texts that come with a package.
 * @param folder Folder of the package.
 * @param files Paths in it; without them, the files directly in the folder.
 */
function textsIn(folder: string, files: string[] = readdirSync(folder)): string[] {
  // Sorted, so that the licence comes before the notices on every system.
  return files.filter((file) => noticeFile.test(basename(file))).sort().map((file) => readText(join(folder, file)))
}

/**
 * The texts for a package that only names its licence: its copyright notice and the standard text of the licence.
 * @param name Name of the package, for the error message.
 * @param license SPDX identifier.
 * @param copyright What the package says about its authors; undefined if it says nothing.
 */
function standardTexts(name: string, license: string, copyright: string | undefined): string[] {
  const file = join(repository, 'build', 'web', 'license-texts', `${license}.txt`)
  // Passing a library on without its licence text would break its terms, so the build stops instead.
  if (!existsSync(file)) throw new Error(`${name} brings no licence text and there is no standard text for "${license}". Add build/web/license-texts/${license}.txt.`)
  // Some packages give only a name.
  const notice = copyright && (/©|copyright/i.test(copyright) ? copyright : `Copyright (c) ${copyright}`)
  return notice ? [notice, readText(file)] : [readText(file)]
}

/** Copyright notices of npm packages that forget to deliver their licence, taken from their source code. */
const missingNotices: Record<string, string> = {
  '@zxcvbn-ts/core': 'Copyright (c) 2012-2016 Dan Wheeler and Dropbox, Inc.\nCopyright (c) 2021 @zxcvbn-ts',
}

/**
 * The common passwords that the server refuses and that the page for the setup rates with. It is data without a package,
 * so nothing else would find it.
 */
export const passwordList = (): Library => ({
  name: 'SecLists',
  version: '2026.2',
  license: 'MIT',
  texts: standardTexts('SecLists', 'MIT', 'Copyright (c) 2018 Daniel Miessler'),
})

/** The fonts of the PDFs. They lie in the server as files without a package, so nothing else would find them either. */
export const documentFonts = (): Library => ({
  name: 'Noto Sans, Noto Serif',
  version: '2.015',
  license: 'OFL-1.1',
  texts: [readText(join(repository, 'src', 'RunnersDesk.Server', 'Documents', 'Fonts', 'OFL.txt'))],
})

/**
 * Describes an npm package from its folder.
 * @param folder The folder of the package in node_modules.
 */
export function npmPackage(folder: string): Library {
  const { name, version, license, author } = JSON.parse(readText(join(folder, 'package.json'))) as {
    name: string
    version: string
    license: string
    author?: string | { name: string }
  }
  const texts = textsIn(folder)
  return { name, version, license, texts: texts.length ? texts : standardTexts(name, license, missingNotices[name] ?? (typeof author === 'object' ? author.name : author)) }
}

/** The part of project.assets.json that is needed here. NuGet writes the file on every restore. */
interface ProjectAssets {
  /** The packages by framework and, for a package of a certain system, by framework and system; keys are `name/version`. */
  targets: Record<string, Record<string, TargetPackage>>
  /** Where each package lies; the same keys. */
  libraries: Record<string, { path: string; files: string[] }>
  /** Folders with unpacked packages. */
  packageFolders: Record<string, unknown>
  project: {
    frameworks: Record<string, {
      /** The packages the project itself names. */
      dependencies: Record<string, { suppressParent?: string }>
      /** The .NET runtime, if it is delivered with the server; versions look like `[10.0.1, 10.0.1]`. */
      downloadDependencies?: { name: string; version: string }[]
    }>
  }
}

/** A package for one framework: what it needs and which of its files are used. */
type TargetPackage = { dependencies?: Record<string, string> } & Partial<Record<'runtime' | 'native' | 'runtimeTargets', Record<string, unknown>>>

/** True if files of the package end up next to the server. `_._` stands for "nothing to deliver". */
const isDelivered = (entry: TargetPackage): boolean =>
  [entry.runtime, entry.native, entry.runtimeTargets].some((files) => Object.keys(files ?? {}).some((file) => !file.endsWith('_._')))

/** Text of an element of a .nuspec file. */
function nuspecValue(nuspec: string, pattern: RegExp): string | undefined {
  return pattern
    .exec(nuspec)?.[1]
    ?.replace(/&#(\d+);/g, (_, code: string) => String.fromCodePoint(Number(code)))
    .replaceAll('&lt;', '<').replaceAll('&gt;', '>').replaceAll('&quot;', '"').replaceAll('&apos;', "'").replaceAll('&amp;', '&')
    .trim()
}

/**
 * Describes a NuGet package.
 * @param name Name of the package.
 * @param version Version of the package.
 * @param folder The folder with the unpacked package.
 * @param files The files of the package.
 */
function nugetPackage(name: string, version: string, folder: string, files: string[]): Library {
  const nuspec = readText(join(folder, files.find((file) => file.endsWith('.nuspec'))!))
  const license = nuspecValue(nuspec, /<license type="expression">([^<]*)/)
  if (!license) throw new Error(`${name} ${version} does not name its licence as an SPDX expression, so the list of libraries cannot show it.`)
  const texts = textsIn(folder, files)
  // A file with notices of third parties alone does not replace the licence of the package itself.
  if (files.some((file) => /^(licen[cs]e|copying)/i.test(basename(file)))) return { name, version, license, texts }
  const copyright = nuspecValue(nuspec, /<copyright>([^<]*)/) || nuspecValue(nuspec, /<authors>([^<]*)/)
  return { name, version, license, texts: [...standardTexts(name, license, copyright), ...texts] }
}

/**
 * The NuGet packages and the .NET runtime that are delivered with the server.
 * @param file Path of project.assets.json of the server.
 * @param desktopFile The same of the program for Windows, which is delivered with the server for Windows only.
 */
export function serverLibraries(file: string, desktopFile?: string): Library[] {
  const assets = JSON.parse(readText(file)) as ProjectAssets
  const [[frameworkName, framework]] = Object.entries(assets.project.frameworks)
  const folderOf = (path: string): string => {
    const folder = Object.keys(assets.packageFolders).map((root) => join(root, path)).find(existsSync)
    if (!folder) throw new Error(`The package ${path} is in none of the NuGet folders. Run dotnet restore.`)
    return folder
  }

  const delivered = new Set<string>()
  for (const target of Object.values(assets.targets)) {
    // NuGet treats names without regard to case.
    const keys = new Map(Object.keys(target).map((key) => [key.split('/')[0].toLowerCase(), key]))
    const seen = new Set<string>()
    const visit = (name: string): void => {
      const key = keys.get(name.toLowerCase())
      if (!key || seen.has(key)) return
      seen.add(key)
      if (isDelivered(target[key])) delivered.add(key)
      Object.keys(target[key].dependencies ?? {}).forEach(visit)
    }
    for (const [name, { suppressParent }] of Object.entries(framework.dependencies)) {
      // PrivateAssets="all" marks tools for the build, which publishing leaves out together with everything they need.
      if (suppressParent !== 'All') visit(name)
    }
  }
  const packages = [...delivered].map((key) => {
    const [name, version] = key.split('/')
    return nugetPackage(name, version, folderOf(assets.libraries[key].path), assets.libraries[key].files)
  })

  // Our packages for Windows and Linux bring .NET along (ADR 0013); NuGet then knows exactly which.
  const downloads = [...(framework.downloadDependencies ?? [])]
  // The program with the symbol near the clock adds the part of .NET for windows.
  if (desktopFile && existsSync(desktopFile) && downloads.some(({ name }) => name.endsWith('.Runtime.win-x64'))) {
    const desktop = JSON.parse(readText(desktopFile)) as ProjectAssets
    downloads.push(...Object.values(desktop.project.frameworks).flatMap(({ downloadDependencies }) => downloadDependencies ?? []).filter(({ name }) => name.includes('.WindowsDesktop.')))
  }
  const runtimes = downloads
    .filter(({ name }) => /^Microsoft\.(NETCore|AspNetCore|WindowsDesktop)\.App\.Runtime\./.test(name))
    .map(({ name, version: range }) => {
      const version = /[^[,\]\s]+/.exec(range)![0]
      const folder = folderOf(join(name.toLowerCase(), version))
      return nugetPackage(name, version, folder, readdirSync(folder))
    })
  // Otherwise .NET comes from the computer or the container image, which has its notices.
  if (runtimes.length === 0) {
    const name = '.NET'
    runtimes.push({ name, version: frameworkName.replace('net', ''), license: 'MIT', texts: standardTexts(name, 'MIT', 'Copyright (c) .NET Foundation and Contributors') })
  }
  return [...packages, ...runtimes]
}

/** SPDX identifiers for the names in the licence report of Gradle, spelled as in build/allowed-licenses-android.json. */
const androidLicenses: Record<string, string> = { 'Apache License, Version 2.0': 'Apache-2.0', 'MIT License': 'MIT', 'The 2-Clause BSD License': 'BSD-2-Clause' }

/**
 * The Java and Kotlin libraries inside the Android app.
 * @param file Path of the report that `./gradlew :app:checkLicense` writes.
 */
export function androidLibraries(file: string): Library[] {
  const { dependencies } = JSON.parse(readText(file)) as { dependencies: { moduleName: string; moduleVersion?: string; moduleLicense?: string }[] }
  return dependencies.map(({ moduleName: name, moduleVersion: version = '', moduleLicense = '' }) => {
    const license = androidLicenses[moduleLicense] ?? moduleLicense
    // The report knows no authors.
    return { name, version, license, texts: standardTexts(name, license, undefined) }
  })
}

/**
 * Puts the list together: sorted by name, every library once and every text once.
 * @param libraries The libraries from all sources.
 */
export function createLibraryList(libraries: Library[]): LibraryList {
  const texts: string[] = []
  const position = (text: string): number => {
    const known = texts.indexOf(text)
    return known >= 0 ? known : texts.push(text) - 1
  }
  const unique = new Map(libraries.map((library) => [`${library.name}/${library.version}`, library]))
  // One fixed language, so that every computer builds the same file. The sign in front of npm names does not count.
  const sortName = ({ name }: Library): string => name.replace(/^[@.]/, '')
  const sorted = [...unique.values()].sort((a, b) => sortName(a).localeCompare(sortName(b), 'en') || a.version.localeCompare(b.version, 'en'))
  return { libraries: sorted.map((library) => ({ ...library, texts: library.texts.map(position) })), texts }
}

/** Where the libraries come from that Vite does not see. */
export interface AboutOptions {
  /** Folder of the app. */
  root: string
  /** npm packages whose code gets into the result in another way than by an import, for example the service worker. */
  packages?: string[]
  /** What is delivered without being a package. */
  others?: Library[]
  /** project.assets.json of the server, if the app is delivered with it and shows its libraries. */
  serverAssets?: string
  /** project.assets.json of the program for Windows. */
  desktopAssets?: string
  /** Licence report of the Android app, if the page is built for it. */
  androidReport?: string
}

/** The part of Vite's plugin context that is used here. The real type would need Vite, which this folder does not have. */
interface BuildContext {
  /** Adds a file to the result. */
  emitFile: (file: { type: 'asset'; fileName: string; source: string }) => string
  /** Shows a warning without stopping the build. */
  warn: (message: string) => void
}

/**
 * Vite plugin that delivers `license.txt` and `libraries.json` with the app and defines `__APP_VERSION__` and `__SOURCE_URL__`.
 * @remarks The development server has the licence but no list of libraries, because nothing is bundled there.
 */
export function about({ root, packages = [], others = [], serverAssets, desktopAssets, androidReport }: AboutOptions) {
  const license = (): string => readFileSync(join(repository, 'LICENSE'), 'utf8')
  return {
    name: 'runnersdesk:about',
    config: () => {
      const props = readText(join(repository, 'Directory.Build.props'))
      const version = readVersion(props)
      return {
        define: { __APP_VERSION__: JSON.stringify(version), __SOURCE_URL__: JSON.stringify(sourceUrl(props, sourceRef(version))) },
        // Vite itself lists the packages it has bundled; generateBundle below completes the file.
        build: { license: { fileName: librariesFile } },
      }
    },
    configureServer({ config, middlewares }: {
      config: { base: string }
      middlewares: { use: (path: string, handler: (request: unknown, response: { setHeader: (name: string, value: string) => void; end: (body: string) => void }) => void) => void }
    }): void {
      middlewares.use(config.base + licenseFile, (_, response) => {
        response.setHeader('Content-Type', 'text/plain')
        response.end(license())
      })
    },
    generateBundle: {
      // After Vite has written its list.
      order: 'post' as const,
      handler(this: BuildContext, _: unknown, bundle: Record<string, { source?: string | Uint8Array }>): void {
        const optional = (file: string | undefined, read: (file: string) => Library[], hint: string): Library[] => {
          if (!file) return []
          if (existsSync(file)) return read(file)
          this.warn(`${librariesFile} is incomplete: ${hint}`)
          return []
        }
        const bundled = JSON.parse(String(bundle[librariesFile].source)) as { name: string; version: string; identifier: string; text?: string }[]
        const list = createLibraryList([
          ...bundled.map(({ name, version, identifier: license, text }) => (text ? { name, version, license, texts: [text.replaceAll('\r\n', '\n')] } : npmPackage(join(root, 'node_modules', name)))),
          ...packages.map((name) => npmPackage(join(root, 'node_modules', name))),
          ...others,
          ...optional(serverAssets, (file) => serverLibraries(file, desktopAssets), 'the libraries of the server are known after "dotnet restore".'),
          ...optional(androidReport, androidLibraries, 'the libraries of the Android app are known after "./gradlew :app:checkLicense".'),
        ])
        delete bundle[librariesFile]
        this.emitFile({ type: 'asset', fileName: librariesFile, source: JSON.stringify(list) })
        this.emitFile({ type: 'asset', fileName: licenseFile, source: license() })
      },
    },
  }
}
