# Ratbite Station 14 Contributing Guidelines

If you're new to developing for SS14, see [Wizden's docs](https://docs.spacestation14.com/)

## Various miscellaneous things to keep in mind:

#### - AI bad, vibecode PR == PR closed[^1]

#### - Test your PR after *any* changes are made to it, not doing so leads to potential bugs going undiscovered

## Modules (where to put new additions)

 - Put new C# in `Content.*/_BRatbite/...` <!-- we don't have a Content.BRatbite :steamsad: -->, but not in `Content.Goobstation.*`!
 - Put new Resources (YAML, textures, Fluent, etc.) in the respective module directory (ex. `Resources/Prototypes/_BRatbite/...`, `Resources/Textures/_BRatbite/...`, etc.)
 - If you're porting/`git cherry-pick`'ing from a different fork, you should leave their code in their modules[^2] for clarity.

## How to properly format YAML

### Field sorting

Keep fields in order like so:
 - For entity prototypes: `type > abstract > parent > id > name > suffix > description > placement > categories`, for example:
```YAML
- type: entity
  abstract: true
  parent: BaseItem
  id: BaseCrowbar
  name: crowbar
  suffix: Some Suffix
  description: A multipurpose tool used for many tasks, such as prying doors or bludgeoning interdimensional invaders.
  placement:
    # ...
  components:
    # ...
```
 - For other prototypes: `type > abstract > parent > id > name (if applicable) > description (if applicable) > ...` <!-- an actual change over trauma's CONTRIBUTING.md? no way... -->

### Indent lists so that they're lined up with whatever called them

#### good:
```YAML
- type: entity
  components:
  - type: Sprite
    layers:
    - state: icon
```
#### bad:
```YAML
- type: entity
  components:
    - type: Sprite
      layers:
        - state: icon
```

### Anchors

Use these to reference previously defined data (instead of just copypasting it)

<!-- no your honor i did not steal this from trauma's CONTRIBUTING.md -->

```YAML
- type: entity
  components:
  - type: EmitSoundOnUse
    sound: &sound
      path: /Audio/Items/honk.ogg
  - type: EmitSoundOnLand
    sound: *sound
  - type: EmitSoundOnTrigger
    sound: *sound
  - type: MeleeWeapon
    sound: *sound
```

## Code comments

Typical format is `Ratbite - <explanation>`, you can omit the `- <explanation>` part if the change is very self explanatory with no context (if unsure, add explanation)

If you're changing a variable include what it used to be, for example:
```YAML
            Piercing: -5 # Ratbite - changed from -4
```

If you're adding stuff to a list where order isn't important (`using` imports, components, etc.), add your changes at the top

```YAML
- type: entity
  name: evil entity or smth
  components:
  # <Ratbite> - added foo and bar for ...
  - type: foo
    ...
  - type: bar
  # </Ratbite>
  - type: abc
    ...
  # more upstream components here
```

This greatly reduces chance of merge conflicts, which greatly reduces the chance that anyone who might want to try to merge upstream will be mad at you!

<br><br>

#### Single line changes:
 - C#:
```C#
    C# code here // Ratbite - <explanation>
```
 - YAML:
```YAML
    YAML here # Ratbite - <explanation>
```

#### Multi-line changes:
 - C#:
```C#
    // <Ratbite> - <explanation>
    ...
    ...
    ...
    // </Ratbite>
```
 - YAML:
```YAML
    # <Ratbite> - <explanation>
    - ...
    - ...
    - ...
    # </Ratbite>
```

<!-- commented out since the PR for engine update isn't merged so we don't technically have partials yet:tm:
TODO: uncomment it out when it gets merged
## Partials

Partials are a semi-new Robust Toolbox feature that lets you modify prototypes without touching the files where they are defined.

This reduces the chance of merge conflicts to 0%!

To use partials, make a new YAML file in `/Resources/Prototypes/_BRatbite/Partials`

You should use them like 95% of the time[^3]. The pain will be worth it.

Example of a Partial Prototype:

<!-- no your honor i did not steal this from trauma's CONTRIBUTING.md --> <!-- i hate HTML comments always being multiline

```YAML
- type: entity # modifying an EntityPrototype
  id: HydroponicsToolClippers # with this ID. It will error if this doesnt' exist.
  name: "evil plant clippers" # replace a prototype field directly
  components: # by default, any components here will be added unless they already exist, then they will be merged.
  - type: Tag # already exists upstream,
    tags:
    - AddedTag # so this gets added to the existing tags instead of removing the original ones
  - type: Tool
    qualities:
    - !Remove Shearing # this quality will be removed, but any others it couldve had are kept
  - type: MeleeWeapon
    damage:
      types: !Clear # remove the existing damage, this will replace it and behave like prototype inheritance
        Blunt: 50
  - !Remove type: PhysicalComposition # remove a component
```
See the xlmdoc of `IPrototypeManager.PartialDirectory` for documentation

-->


[^1]: This includes porting vibecode from other servers, ex. Funky's MalfAI. (see [README.md](./master/README.md#ai-generated-contributions-disclaimer) for more information)
[^2]: If what you're porting has a ton of new shit in upstream locations, consider seperating it to the fork you're porting from's module. Not needed tho.
<!-- TODO: uncomment out when engine update  [^3]: Partials are pretty shitcoded, they might not let you do some things.   -->
