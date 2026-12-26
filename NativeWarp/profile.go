package main

import (
	"context"
	"encoding/base64"
	"encoding/hex"
	"errors"
	"fmt"
	"github.com/amnezia-vpn/amneziawg-go/v3/conn"
	"github.com/amnezia-vpn/amneziawg-go/v3/device"
	"github.com/amnezia-vpn/amneziawg-go/v3/tun/netstack"
	"net"
	"net/netip"
	"regexp"
	"strconv"
	"strings"
	"sync/atomic"
)

var invalid = errors.New("invalid")

func validKey(key string) bool {
	b, e := base64.StdEncoding.Strict().DecodeString(key)
	return e == nil && len(b) == 32 && string(b) != string(make([]byte, 32))
}
func keyHex(k string) string {
	b, _ := base64.StdEncoding.DecodeString(k)
	return hex.EncodeToString(b)
}

type profile struct {
	bind               *observedBind
	host, port, config string
	mtu                int
	addresses, dns     []netip.Addr
}

func allowed(ip netip.Addr) bool {
	return ip.IsGlobalUnicast() && !ip.IsPrivate() && ip.Zone() == "" && !netip.MustParsePrefix("100.64.0.0/10").Contains(ip)
}
func endpointHost(host string) bool {
	if ip, e := netip.ParseAddr(host); e == nil {
		return allowed(ip.Unmap())
	}
	if len(host) > 253 || !strings.Contains(host, ".") {
		return false
	}
	for _, part := range strings.Split(host, ".") {
		if len(part) < 1 || len(part) > 63 || part[0] == '-' || part[len(part)-1] == '-' {
			return false
		}
		for _, ch := range part {
			if !(ch >= 'a' && ch <= 'z' || ch >= '0' && ch <= '9' || ch == '-') {
				return false
			}
		}
	}
	return true
}

var packetTag = regexp.MustCompile(`^<(b 0x(?:[a-fA-F0-9]{2})+|t|r [0-9]{1,4})>`)

func packet(s string) bool {
	size := 0
	for s != "" {
		m := packetTag.FindStringSubmatch(s)
		if m == nil {
			return false
		}
		switch m[1][0] {
		case 't':
			size += 8
		case 'b':
			size += (len(m[1]) - 4) / 2
		case 'r':
			n, _ := strconv.Atoi(m[1][2:])
			size += n
		}
		s = strings.TrimSpace(s[len(m[0]):])
	}
	return size > 0 && size <= 1450
}
func number(s string, min, max int) bool {
	a, b, ok := strings.Cut(s, "-")
	i, e := strconv.Atoi(a)
	if e != nil || i < min || i > max {
		return false
	}
	if !ok {
		return true
	}
	j, e := strconv.Atoi(b)
	return e == nil && j >= i && j <= max
}
func parse(text string) (*profile, error) {
	if len(text) > 65536 {
		return nil, invalid
	}
	p := &profile{mtu: 1280}
	fields := map[string]string{}
	section := 0
	for _, line := range strings.Split(strings.TrimPrefix(text, "\ufeff"), "\n") {
		line, _, _ = strings.Cut(line, "#")
		line = strings.TrimSpace(line)
		if line == "" || strings.HasPrefix(line, ";") {
			continue
		}
		if section == 0 && strings.EqualFold(line, "[Interface]") {
			section++
			continue
		}
		if section == 1 && strings.EqualFold(line, "[Peer]") {
			section++
			continue
		}
		k, v, ok := strings.Cut(line, "=")
		k = strings.ToLower(strings.TrimSpace(k))
		v = strings.TrimSpace(v)
		if ok && section == 1 && v == "" && len(k) == 2 && k[0] == 'i' && k[1] >= '1' && k[1] <= '5' {
			continue
		}
		peer := k == "presharedkey" || k == "endpoint" || k == "publickey" || k == "allowedips" || k == "persistentkeepalive"
		if !ok || section == 0 || peer != (section == 2) || v == "" || strings.ContainsAny(v, "\r\x00") {
			return nil, invalid
		}
		if fields[k] != "" {
			if k != "address" && k != "dns" && k != "allowedips" {
				return nil, invalid
			}
			v = fields[k] + "," + v
		}
		fields[k] = v
	}
	if !validKey(fields["privatekey"]) || !validKey(fields["publickey"]) {
		return nil, invalid
	}
	host, port, err := net.SplitHostPort(fields["endpoint"])
	host = strings.ToLower(strings.TrimSuffix(host, "."))
	if err != nil || !endpointHost(host) || !number(port, 1, 65535) || strings.Contains(port, "-") {
		return nil, invalid
	}
	p.host = host
	p.port = port
	options := ""
	have4, have6 := false, false
	for k, v := range fields {
		name := k
		switch k {
		case "presharedkey", "privatekey", "publickey", "endpoint", "allowedips", "persistentkeepalive":
			continue
		case "address", "dns":
			for _, part := range strings.Split(v, ",") {
				raw, _, has := strings.Cut(strings.TrimSpace(part), "/")
				if has {
					if _, err := netip.ParsePrefix(strings.TrimSpace(part)); err != nil {
						return nil, invalid
					}
				}
				addr, e := netip.ParseAddr(raw)
				if e != nil || addr.Zone() != "" || addr.Is4In6() || !addr.IsGlobalUnicast() || has && k == "dns" {
					return nil, invalid
				}
				if k == "dns" {
					p.dns = append(p.dns, addr)
				} else {
					if addr.Is4() {
						if have4 {
							return nil, invalid
						}
						have4 = true
					} else {
						if have6 {
							return nil, invalid
						}
						have6 = true
					}
					p.addresses = append(p.addresses, addr)
				}
			}
			continue
		case "mtu":
			p.mtu, err = strconv.Atoi(v)
			if err != nil || p.mtu < 1280 || p.mtu > 1500 {
				return nil, invalid
			}
			continue
		case "jc", "jmin", "jmax":
			limit := 1450
			if k == "jc" {
				limit = 25
			}
			if !number(v, 0, limit) || strings.Contains(v, "-") {
				return nil, invalid
			}
		case "s1", "s2", "s3", "s4":
			if !number(v, 0, 1200) || strings.Contains(v, "-") {
				return nil, invalid
			}
		case "h1", "h2", "h3", "h4":
			if !number(v, 1, 4294967295) {
				return nil, invalid
			}
		case "i1", "i2", "i3", "i4", "i5":
			if !packet(v) {
				return nil, invalid
			}
		case "disablecookies", "randomtrailers":
			if v != "false" && v != "0" && v != "off" {
				return nil, invalid
			}
			continue
		case "contentpaddingaddition", "rekeyaftertime", "rekeytimeout", "rejectaftertime", "keepalivetimeout", "maxhandshakeattempts":
			name = map[string]string{"contentpaddingaddition": "content_padding_addition", "rekeyaftertime": "rekey_after_time", "rekeytimeout": "rekey_timeout", "rejectaftertime": "reject_after_time", "keepalivetimeout": "keepalive_timeout", "maxhandshakeattempts": "max_handshake_attempts"}[k]
			if !number(v, 1, 300) {
				return nil, invalid
			}
		default:
			return nil, invalid
		}
		options += name + "=" + v + "\n"
	}
	if !have4 || len(p.dns) > 4 {
		return nil, invalid
	}
	if len(p.dns) == 0 {
		p.dns = []netip.Addr{netip.MustParseAddr("1.1.1.1")}
	}
	min, _ := strconv.Atoi(fields["jmin"])
	max, _ := strconv.Atoi(fields["jmax"])
	if min > max {
		return nil, invalid
	}
	p.config = "private_key=" + keyHex(fields["privatekey"]) + "\n" + options + "public_key=" + keyHex(fields["publickey"]) + "\n"
	if key := fields["presharedkey"]; key != "" {
		if !validKey(key) {
			return nil, invalid
		}
		p.config += "preshared_key=" + keyHex(key) + "\n"
	}
	if ka := fields["persistentkeepalive"]; ka != "" {
		if !number(ka, 0, 3600) {
			return nil, invalid
		}
		p.config += "persistent_keepalive_interval=" + ka + "\n"
	}
	full := false
	for _, r := range strings.Split(fields["allowedips"], ",") {
		r = strings.TrimSpace(r)
		switch r {
		case "0.0.0.0/0":
			full = true
		case "::/0":
			if !have6 {
				continue
			}
		default:
			return nil, errors.New("routes")
		}
		p.config += "allowed_ip=" + r + "\n"
	}
	if !full {
		return nil, invalid
	}
	return p, nil
}
func (p *profile) endpoint(ctx context.Context) (netip.AddrPort, error) {
	ips, e := net.DefaultResolver.LookupNetIP(ctx, "ip", p.host)
	if e == nil {
		for _, a := range ips {
			if allowed(a.Unmap()) {
				return netip.ParseAddrPort(net.JoinHostPort(a.Unmap().String(), p.port))
			}
		}
	}
	return netip.AddrPort{}, errors.New("endpoint")
}

// Record only whether the OS accepted outbound datagrams and returned a peer response.
type observedBind struct {
	conn.Bind
	sent, received atomic.Bool
	peer           netip.AddrPort
}

func (b *observedBind) Send(bufs [][]byte, ep conn.Endpoint) error {
	err := b.Bind.Send(bufs, ep)
	if err == nil {
		b.sent.Store(true)
	}
	return err
}
func (b *observedBind) Open(port uint16) ([]conn.ReceiveFunc, uint16, error) {
	fns, bound, err := b.Bind.Open(port)
	for i, read := range fns {
		fns[i] = func(packets [][]byte, sizes []int, eps []conn.Endpoint) (int, error) {
			n, e := read(packets, sizes, eps)
			for j := 0; j < n; j++ {
				if sizes[j] > 0 && eps[j] != nil && eps[j].DstToString() == b.peer.String() {
					b.received.Store(true)
				}
			}
			return n, e
		}
	}
	return fns, bound, err
}
func (p *profile) open(ep netip.AddrPort) (*device.Device, *netstack.Net, error) {
	tun, stack, e := netstack.CreateNetTUN(p.addresses, p.dns, p.mtu)
	if e != nil {
		return nil, nil, invalid
	}
	p.bind = &observedBind{Bind: conn.NewStdNetBind(), peer: ep}
	d := device.NewDevice(tun, p.bind, device.NewLogger(device.LogLevelSilent, ""))
	if e = d.IpcSet(p.config + fmt.Sprintf("endpoint=%s\n", ep)); e != nil {
		d.Close()
		return nil, nil, invalid
	}
	if e = d.Up(); e != nil {
		d.Close()
		return nil, nil, invalid
	}
	return d, stack, nil
}
