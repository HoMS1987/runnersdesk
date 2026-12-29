import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { dirname, join } from 'node:path'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { androidLibraries, createLibraryList, documentFonts, npmPackage, passwordList, readVersion, serverLibraries, sourceRef, sourceUrl } from '../../../build/web/about.mts'

/** What a target of project.assets.json says about a package that brings an assembly. */
const delivered = (dependencies: Record<string, string> = {}) => ({ type: 'package', dependencies, runtime: { 'lib/net10.0/a.dll': {} } })

// Proves the build step of both apps (build/web/about.mts): the right version and source, and every delivered library with the texts
// its licence asks for. The file belongs to tsconfig.node.json because it needs the types of Node.
describe('about build step', () => {
  /** Stands for the NuGet folder and the files of the build. */
  let folder: string

  beforeEach(() => {
    folder = mkdtempSync(join(tmpdir(), 'runnersdesk-about-'))
  })
  afterEach(() => rmSync(folder, { recursive: true }))

  /** Writes a file below the test folder and returns its path. */
  function write(path: string, content: string): string {
    const file = join(folder, path)
    mkdirSync(dirname(file), { recursive: true })
    writeFileSync(file, content)
    return file
  }

  /** Unpacks a NuGet package and returns its entry in `libraries`. */
  function nuget(key: string, metadata: string, files: Record<string, string> = {}): { path: string; files: string[] } {
    const path = key.toLowerCase()
    const all: Record<string, string> = { 'a.nuspec': `<package><metadata>${metadata}</metadata></package>`, ...files }
    for (const [name, content] of Object.entries(all)) write(`${path}/${name}`, content)
    return { path, files: Object.keys(all) }
  }

  const mit = '<license type="expression">MIT</license>'

  it.each([
    ['<VersionPrefix>1.2.3</VersionPrefix><VersionSuffix>rc04</VersionSuffix>', '1.2.3-rc04'],
    ['<VersionPrefix>1.2.3</VersionPrefix><VersionSuffix></VersionSuffix>', '1.2.3'],
    ['<VersionPrefix>1.2.3</VersionPrefix>', '1.2.3'],
  ])('reads the version from %s', (props, version) => {
    expect(readVersion(props)).toBe(version)
  })

  it('takes the address of the source code from the one place where it is written', () => {
    expect(sourceUrl('<SourceCodeUrl>https://example.org/fork/src/{ref}/</SourceCodeUrl>', 'abc')).toBe('https://example.org/fork/src/abc/')
    expect(() => sourceUrl('<VersionPrefix>1.2.3</VersionPrefix>', 'abc')).toThrow('SourceCodeUrl')
  })

  // The tag of a release does not exist yet while it is built, and a build between two releases has none at all.
  it('links to the tag in a release, otherwise to the commit, and to the version without Git', () => {
    const noGit = () => {
      throw new Error('not a repository')
    }
    expect(sourceRef('1.2.3', { SOURCE_REF: '1.2.3-tag' }, () => 'commit')).toBe('1.2.3-tag')
    expect(sourceRef('1.2.3', {}, () => 'commit')).toBe('commit')
    expect(sourceRef('1.2.3', {}, noGit)).toBe('1.2.3')
  })

  it('names the authors also where a package forgets them, and those of the list of passwords', () => {
    write('zxcvbn/package.json', JSON.stringify({ name: '@zxcvbn-ts/core', version: '1.0.0', license: 'MIT', author: 'Somebody' }))
    write('other/package.json', JSON.stringify({ name: 'other', version: '1.0.0', license: 'MIT', author: { name: 'Somebody' } }))

    expect(npmPackage(join(folder, 'zxcvbn')).texts[0]).toBe('Copyright (c) 2012-2016 Dan Wheeler and Dropbox, Inc.\nCopyright (c) 2021 @zxcvbn-ts')
    expect(npmPackage(join(folder, 'other')).texts[0]).toBe('Copyright (c) Somebody')
    expect(passwordList()).toMatchObject({ license: 'MIT', texts: ['Copyright (c) 2018 Daniel Miessler', expect.stringContaining('Permission is hereby granted')] })
  })

  it('names the fonts of the PDFs with their licence', () => {
    expect(documentFonts()).toMatchObject({ license: 'OFL-1.1', texts: [expect.stringMatching(/^Copyright 2022 The Noto Project Authors[^]*SIL OPEN FONT LICENSE/)] })
  })

  it('lists the packages delivered with the server, with their own texts or the standard ones', () => {
    const file = write('project.assets.json', JSON.stringify({
      targets: {
        'net10.0': {
          'Direct/1.0.0': delivered({ indirect: '2.0.0', Empty: '1.0.0' }),
          'Indirect/2.0.0': { type: 'package', runtimeTargets: { 'runtimes/linux-x64/native/a.so': {} } },
          'Empty/1.0.0': { type: 'package', dependencies: { Behind: '1.0.0' }, runtime: { 'lib/net10.0/_._': {} } },
          'Behind/1.0.0': delivered(),
          'Tool/1.0.0': delivered({ OnlyForTool: '1.0.0' }),
          'OnlyForTool/1.0.0': delivered(),
        },
      },
      libraries: {
        'Direct/1.0.0': nuget('Direct/1.0.0', `${mit}<authors>Ignored</authors>`, { 'LICENSE.md': 'Own licence\r\nof Direct\r\n', 'THIRD-PARTY-NOTICES.TXT': 'Others', 'readme.md': 'No' }),
        'Indirect/2.0.0': nuget('Indirect/2.0.0', '<license type="expression">Apache-2.0</license><copyright>&#169; A &amp; B</copyright><authors>Ignored</authors>'),
        'Behind/1.0.0': nuget('Behind/1.0.0', `${mit}<authors>Some Body</authors>`, { NOTICE: 'Notice of Behind' }),
        'Tool/1.0.0': nuget('Tool/1.0.0', mit),
        'OnlyForTool/1.0.0': nuget('OnlyForTool/1.0.0', mit),
      },
      packageFolders: { [join(folder, 'missing')]: {}, [folder]: {} },
      project: { frameworks: { 'net10.0': { dependencies: { Direct: {}, Tool: { suppressParent: 'All' } } } } },
    }))

    const found = serverLibraries(file)

    expect(found.map(({ name, version, license }) => [name, version, license])).toEqual([
      ['Direct', '1.0.0', 'MIT'], ['Indirect', '2.0.0', 'Apache-2.0'], ['Behind', '1.0.0', 'MIT'], ['.NET', '10.0', 'MIT'],
    ])
    expect(found[0]!.texts).toEqual(['Own licence\nof Direct', 'Others'])
    expect(found[1]!.texts).toEqual(['© A & B', expect.stringMatching(/^Apache License[\s\S]*END OF TERMS AND CONDITIONS/)])
    expect(found[2]!.texts).toEqual(['Copyright (c) Some Body', expect.stringMatching(/^Permission is hereby granted[\s\S]*WITHOUT WARRANTY/), 'Notice of Behind'])
    expect(found[3]!.texts[0]).toBe('Copyright (c) .NET Foundation and Contributors')
  })

  it('names the .NET runtime with its notices where the server brings it along', () => {
    for (const name of ['Microsoft.NETCore.App.Runtime.win-x64', 'Microsoft.AspNetCore.App.Runtime.win-x64']) nuget(`${name}/10.0.7`, mit, { 'LICENSE.TXT': name, 'THIRD-PARTY-NOTICES.TXT': 'Others' })
    const exactly = '[10.0.7, 10.0.7]'
    const file = write('project.assets.json', JSON.stringify({
      targets: {}, libraries: {}, packageFolders: { [folder]: {} },
      project: { frameworks: { 'net10.0': { dependencies: {}, downloadDependencies: [
        { name: 'Microsoft.AspNetCore.App.Runtime.win-x64', version: exactly },
        { name: 'Microsoft.NETCore.App.Host.win-x64', version: exactly },
        { name: 'Microsoft.NETCore.App.Runtime.win-x64', version: exactly },
      ] } } },
    }))

    expect(serverLibraries(file)).toEqual(['AspNetCore', 'NETCore'].map((part) => {
      const name = `Microsoft.${part}.App.Runtime.win-x64`
      return { name, version: '10.0.7', license: 'MIT', texts: [name, 'Others'] }
    }))
  })

  it('adds the part of .NET for windows only where the server is made for Windows', () => {
    const exactly = '[10.0.7, 10.0.7]'
    const runtime = (part: string, system: string) => {
      const name = `Microsoft.${part}.App.Runtime.${system}`
      nuget(`${name}/10.0.7`, mit, { 'LICENSE.TXT': name })
      return { name, version: exactly }
    }
    const assets = (name: string, framework: string, downloadDependencies: object[]) => write(`${name}/project.assets.json`, JSON.stringify({
      targets: {}, libraries: {}, packageFolders: { [folder]: {} }, project: { frameworks: { [framework]: { dependencies: {}, downloadDependencies } } },
    }))
    const desktop = assets('desktop', 'net10.0-windows', [runtime('NETCore', 'win-x64'), runtime('WindowsDesktop', 'win-x64')])
    const names = (system: string) => serverLibraries(assets('server', 'net10.0', [runtime('NETCore', system)]), desktop).map(({ name }) => name)

    expect(names('win-x64')).toEqual(['Microsoft.NETCore.App.Runtime.win-x64', 'Microsoft.WindowsDesktop.App.Runtime.win-x64'])
    expect(names('linux-x64')).toEqual(['Microsoft.NETCore.App.Runtime.linux-x64'])
  })

  // Passing a library on without its licence would break its terms; that must stop the build and not only leave a gap.
  it('refuses a library whose licence text it does not have', () => {
    const report = (moduleLicense: string) => write('index.json', JSON.stringify({ dependencies: [{ moduleName: 'org.example:a', moduleVersion: '1.0', moduleLicense }] }))

    expect(() => androidLibraries(report('Unknown Licence'))).toThrow('org.example:a brings no licence text and there is no standard text for "Unknown Licence"')
    expect(androidLibraries(report('Apache License, Version 2.0'))).toEqual([{ name: 'org.example:a', version: '1.0', license: 'Apache-2.0', texts: [expect.stringContaining('Apache License')] }])
  })

  it('sorts the libraries, drops repeated ones and keeps every text once', () => {
    const library = (name: string, version: string, ...texts: string[]) => ({ name, version, license: 'MIT', texts })

    expect(createLibraryList([library('uqr', '1', 'x', 'y'), library('@b/c', '2', 'y'), library('Archive', '1', 'z'), library('@b/c', '1', 'y'), library('uqr', '1', 'x', 'y')])).toEqual({
      texts: ['z', 'y', 'x'],
      libraries: [
        { name: 'Archive', version: '1', license: 'MIT', texts: [0] },
        { name: '@b/c', version: '1', license: 'MIT', texts: [1] },
        { name: '@b/c', version: '2', license: 'MIT', texts: [1] },
        { name: 'uqr', version: '1', license: 'MIT', texts: [2, 1] },
      ],
    })
  })
})
