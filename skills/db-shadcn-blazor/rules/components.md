# Components and composition

## Items live inside their group

```razor
@* Incorrect: orphan item. *@
<SelectContent>
    <SelectItem Value="@("a")">A</SelectItem>
</SelectContent>

@* Correct. *@
<SelectContent>
    <SelectGroup>
        <SelectLabel>Letters</SelectLabel>
        <SelectItem Value="@("a")">A</SelectItem>
    </SelectGroup>
</SelectContent>
```

The same rule holds for `DropdownMenuItem` → `DropdownMenuGroup`, `CommandItem` →
`CommandGroup`, `ContextMenuItem` → `ContextMenuGroup`, `MenubarItem` → `MenubarGroup`.

## Tabs

```razor
<Tabs @bind-Value="_tab">
    <TabsList>
        <TabsTrigger Value="@("account")">Account</TabsTrigger>
        <TabsTrigger Value="@("password")">Password</TabsTrigger>
    </TabsList>
    <TabsContent Value="@("account")">...</TabsContent>
    <TabsContent Value="@("password")">...</TabsContent>
</Tabs>
```

`TabsTrigger` must be inside `TabsList`; `TabsContent` values must match the trigger values.

## Card

```razor
<Card>
    <CardHeader>
        <CardTitle>Team</CardTitle>
        <CardDescription>Manage your team members.</CardDescription>
        <CardAction><Button Size="ButtonSize.Sm">Invite</Button></CardAction>
    </CardHeader>
    <CardContent>...</CardContent>
    <CardFooter>...</CardFooter>
</Card>
```

Do not put a title, description and content all into `CardContent`; the header parts carry the
right spacing and typography.

## Overlays

Every overlay needs a title:

```razor
<Dialog>
    <DialogTrigger><Button>Open</Button></DialogTrigger>
    <DialogContent>
        <DialogHeader>
            <DialogTitle>Title</DialogTitle>
            <DialogDescription>Supporting text.</DialogDescription>
        </DialogHeader>
        ...
    </DialogContent>
</Dialog>
```

Use `Class="sr-only"` on a title that must be visually hidden. The same applies to `SheetTitle`,
`DrawerTitle` and `AlertDialogTitle`.

Choose the overlay by intent:

| Intent | Component |
| --- | --- |
| Modal task or form | `Dialog` |
| Side panel | `Sheet` |
| Bottom sheet on mobile | `Drawer` |
| Destructive confirmation | `AlertDialog` |
| Small info popup | `Popover`, `Tooltip`, `HoverCard` |
| Menu of actions | `DropdownMenu`, `ContextMenu`, `Menubar` |

## Avatar

```razor
<Avatar>
    <AvatarImage Src="..." Alt="Ada" />
    <AvatarFallback>AD</AvatarFallback>
</Avatar>
```

`AvatarFallback` is required; the image may fail.

## Use the component, not custom markup

| Instead of | Use |
| --- | --- |
| a styled `div` callout | `Alert`, `AlertTitle`, `AlertDescription` |
| custom empty-state markup | `Empty`, `EmptyHeader`, `EmptyMedia`, `EmptyTitle`, `EmptyDescription`, `EmptyContent` |
| `<hr>` or `border-t` div | `Separator` |
| `animate-pulse` skeleton | `Skeleton` |
| a styled status span | `Badge` |
| a hand-rolled loading button | `Button Disabled="true"` + `Spinner` |
| a custom item card | `Item`, `ItemMedia`, `ItemContent`, `ItemTitle`, `ItemDescription`, `ItemActions` |
| a manual toggle set | `ToggleGroup` + `ToggleGroupItem` |
| a custom table wrapper | `Table` or `DataTable<TItem>` |
