"""Two-tier baggage stand. Local to Suitcase stand, front at -Z, metres / Y up."""


def corners(w, d, r, steps=4):
    for i, (sx, sz) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        for j in range(steps + 1):
            a = (i + j/steps)*pi/2
            yield sx*(w-r) + r*cos(a), sz*(d-r) + r*sin(a)


def deck(m, w, d, r, profile):
    mesh(m, [[V((x, y, z)) for x, z in corners(w-inset, d-inset, r-inset)]
             for y, inset in profile])


def rivet(p, axis):
    spin('iron', p, axis, [(-.001, .010), (.001, .010)], 10)
    spin('nickel', p, axis, [(.0008, .007), (.003, .0065), (.0044, .004)], 10)


def caster(x, z, yaw):
    # Trail keeps the wheel clear of the swivel race. The fork and brake
    # turn as a unit under the fixed square mounting plate.
    p = V((x, 0, z))
    turn = rot(yaw)
    travel, axle = turn @ X, turn @ Z
    hub = p + travel*.026 + Y*.048
    box('cast', p+Y*.123, (.083, .01, .076), .003)
    spin('iron', p, Y, [(.109, .028), (.113, .033), (.119, .033)], 16)
    spin('nickel', p, Y, [(.103, .030), (.104, .032), (.108, .032), (.110, .029)], 16)
    spin('cast', p, Y, [(.097, .027), (.099, .031), (.104, .031)], 16)
    spin('rubber', hub, axle, [
        (-.016, .029), (-.016, .041), (-.014, .046), (-.010, .048),
        (.010, .048), (.014, .046), (.016, .041), (.016, .029)], 24, True)
    spin('alloy', hub, axle, [
        (-.011, .020), (-.011, .024), (-.015, .026), (-.015, .030),
        (.015, .030), (.015, .026), (.011, .024), (.011, .020)], 20)
    rod('iron', hub-axle*.020, hub+axle*.020, .016, 16)
    cheek = [(-.020, .100), (.021, .100), (.038, .057), (.039, .046),
             (.036, .039), (.029, .035), (.021, .035), (.014, .039), (-.019, .086)]
    for side in (-1, 1):
        normal = axle*side
        mesh('alloy', [[p + normal*w + travel*u + Y*v for u, v in cheek]
                       for w in (.019, .024)], .0013)
        fastener(hub+normal*.024, normal, .008)
    if z < 0:
        # Toe pedal, raised anti-slip ribs and the two pivot arms.
        for side in (-1, 1):
            mesh('iron', [[p + axle*(side*w) + travel*u + Y*v
                           for u, v in ((.017, .064), (.028, .077), (.090, .072),
                                        (.091, .064), (.055, .065), (.028, .058))]
                          for w in (.023, .027)], .001)
            rivet(p+axle*(side*.027)+travel*.025+Y*.068, axle*side)
        box('oxide', p+travel*.092+Y*.073, (.034, .008, .057), .002, turn)
        for i in (-1, 0, 1):
            box('rubber', p+travel*(.092+i*.008)+Y*.077, (.004, .003, .046), .0008, turn)


def end_frame(s):
    # One bent rectangular tube on each end, like the legs of the oak settle.
    path = [(-.170, .143, 0)]
    for i in range(13):
        a = i*pi/12
        path.append(((-.112 if i <= 6 else .112) - .058*cos(a), .659+.058*sin(a), a))
        if i == 6:
            path.append((.112, .717, a))
    path.append((.170, .143, pi))
    mesh('cast', [[V((s*.332+x, y-v*sin(a), z+v*cos(a)))
                   for x, v in corners(.019, .021, .006, 3)]
                  for z, y, a in path])
    for t in (-1, 1):
        # The folded side plate sweeps away from the upright into the tray.
        web = [(.191, .149), (.191, .257), (.184, .266), (.163, .266),
               (.154, .259), (.145, .222), (.137, .207), (.123, .194),
               (.104, .186), (.055, .175), (.045, .167), (.045, .149)]
        mesh('oxide', [[V((s*x, y, t*z)) for z, y in web] for x in (.350, .357)], .002)
        rivet((s*.357, .242, t*.171), X*s)
        rivet((s*.357, .201, t*.171), X*s)
        rivet((s*.332, .150, t*.209), Z*t)
        rivet((s*.332, .725, t*.205), Z*t)
        rivet((s*.365, .150, t*.116), X*s)
        rivet((s*.365, .725, t*.116), X*s)


def wear():
    # Short irregular bands on the round-overs, concentrated near corners.
    # Keep the seed independent of the other workstation assemblies.
    sample = random.Random(208).uniform
    for i in range(28):
        x = (i-13.5)*.024 + sample(-.003, .003)
        if abs(x) > .25 or sample(0, 1) < .35:
            width, depth = sample(.002, .010), sample(.001, .005)
            mesh('alloy', [[V((x+width*u, y, z)) for y, z in (
                (.171-depth*h, -.20945), (.1712, -.20945),
                (.1745, -.2078), (.172, -.206), (.171-depth*h, -.207))]
                for u, h in ((-1, .1), (-.35, 1), (.32, .4), (1, .06))])
        if sample(0, 1) < .45:
            # Stay clear of the adjacent mark at the minimum 18 mm spacing.
            width = sample(.003, .0085)
            mesh('rim', [[V((x+width*u, y, z)) for y, z in (
                (.784, -.22435), (.7845+.0025*h, -.224+.0028*h), (.783, -.222))]
                for u, h in ((-1, .1), (.12, 1), (1, .13))])


# Drawn steel bottom pan with a rolled rim and a ribbed rubber liner.
deck('oxide', .365, .209, .032, [
    (.126, .006), (.128, .002), (.132, 0), (.171, 0), (.175, .002),
    (.176, .005), (.175, .008), (.171, .010), (.149, .010), (.144, .015)])
deck('rubber', .292, .183, .018, [(.143, 0), (.148, 0), (.150, .002)])
for i in range(-5, 6):
    box('rubber', (0, .151, i*.031), (.546, .006, .012), .002)
for s in (-1, 1):
    end_frame(s)
    caster(.314*s, -.157, (0 if s < 0 else 180) + 12*s)
    caster(.314*s, .157, (0 if s < 0 else 180) - 24*s)

# Upper apron and the backing for FirstArrival's temporary luggage sign.
deck('oxide', .365, .205, .026, [
    (.704, .005), (.705, .002), (.708, 0), (.741, 0), (.744, .003)])
deck('cast', .368, .210, .024, [(.743, .002), (.745, 0), (.749, 0)])
box('cast', (0, .681, -.203), (.595, .122, .025), .008, seg=2)
for s in (-1, 1):
    rivet((s*.283, .681, -.2155), -Z)
for y in (.635, .726):
    box('iron', (0, y, -.2155), (.518, .006, .003), .001)

# The case sits at .790, with two straps extending 2 mm below its base.
# Only the brass studs outside the case footprint reach the full .792.
deck('oak', .380, .225, .026, [
    (.748, .006), (.749, .003), (.752, .001), (.755, 0),
    (.780, 0), (.784, .001), (.7865, .004), (.7876, .008)])
for s in (-1, 1):
    box('rubber', (s*.190, .7885, 0), (.076, .003, .367), .001)
    box('alloy', (s*.369, .788, 0), (.013, .002, .364), .0007)
    for z in (-.167, .167):
        spin('brass', (s*.369, .789, z), Y, [(-.001, .005), (.001, .005), (.003, .003)], 12)

wear()
finish('Cart')
