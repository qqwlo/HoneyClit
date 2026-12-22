package main

import (
	"bufio"
	"context"
	"crypto/subtle"
	"encoding/binary"
	"encoding/json"
	"errors"
	"github.com/amnezia-vpn/amneziawg-go/v3/tun/netstack"
	M "github.com/sagernet/sing/common/metadata"
	"github.com/sagernet/sing/common/uot"
	s "github.com/sagernet/sing/protocol/socks/socks5"
	"io"
	"net"
	"net/http"
	"net/netip"
	"os"
	"strings"
	"sync"
	"time"
)

type command struct {
	Action, Config, Password, Version string
	Consent, IPv6, Generated          bool
}
type response struct {
	Error, Config, Host, IP string
	Port                    int
	IPv6                    bool
}

func main() {
	var cmd command
	reader := bufio.NewReader(os.Stdin)
	enc := json.NewEncoder(os.Stdout)
	if json.NewDecoder(io.LimitReader(reader, 512<<10)).Decode(&cmd) != nil {
		return
	}
	if err := run(cmd, enc); err != nil {
		enc.Encode(response{Error: err.Error()})
	}
}
func run(cmd command, enc *json.Encoder) error {
	ctx, cancel := context.WithTimeout(context.Background(), 22*time.Second)
	defer cancel()
	switch cmd.Action {
	case "create":
		if !cmd.Consent {
			return invalid
		}
		client := &http.Client{Transport: &http.Transport{DisableKeepAlives: true}, CheckRedirect: func(*http.Request, []*http.Request) error { return http.ErrUseLastResponse }}
		var e error
		cmd.Config, e = register(ctx, client, cmd.Version, cmd.IPv6)
		if e != nil {
			return e
		}
	case "import", "start":
	default:
		return invalid
	}
	if cmd.Action == "start" && cmd.Generated {
		i, err := bindingRequest()
		if err != nil {
			return invalid
		}
		cmd.Config = strings.Replace(cmd.Config, "[Peer]", "I1 = "+i+"\n[Peer]", 1)
	}
	p, e := parse(cmd.Config)
	if e != nil {
		return e
	}
	reply := response{Host: p.host, IPv6: len(p.addresses) > 1}
	if cmd.Action != "start" {
		reply.Config = cmd.Config
		return enc.Encode(reply)
	}
	if len(cmd.Password) != 32 {
		return invalid
	}
	ep, e := p.endpoint(ctx)
	if e != nil {
		return e
	}
	d, stack, e := p.open(ep)
	if e != nil {
		return e
	}
	defer d.Close()
	// Trigger a handshake without depending on the profile DNS resolver.
	probe, stop := context.WithTimeout(ctx, 5500*time.Millisecond)
	c, err := stack.DialContext(probe, "tcp", "1.1.1.1:443")
	stop()
	if err == nil {
		c.Close()
	} else {
		status, _ := d.IpcGet()
		if strings.Contains(status, "last_handshake_time_sec=0\n") {
			if !p.bind.sent.Load() {
				return errors.New("send")
			}
			if !p.bind.received.Load() {
				return errors.New("noReply")
			}
			return errors.New("handshake")
		}
		return errors.New("path")
	}
	listener, e := net.Listen("tcp4", "127.0.0.1:0")
	if e != nil {
		return invalid
	}
	defer listener.Close()
	reply.Port = listener.Addr().(*net.TCPAddr).Port
	reply.IP = ep.Addr().String()
	if enc.Encode(reply) != nil {
		return invalid
	}
	slots := make(chan struct{}, 256)
	for {
		c, e := listener.Accept()
		if e != nil {
			return invalid
		}
		select {
		case slots <- struct{}{}:
			go func() { defer func() { <-slots }(); serve(c, stack, cmd.Password, p.addresses) }()
		default:
			c.Close()
		}
	}
}

// SOCKS5 is private to the core. Even datagrams use the authenticated stream.
func serve(c net.Conn, stack *netstack.Net, password string, addresses []netip.Addr) {
	defer c.Close()
	c.SetDeadline(time.Now().Add(10 * time.Second))
	r := bufio.NewReader(c)
	auth, e := s.ReadAuthRequest(r)
	if e != nil || len(auth.Methods) != 1 || auth.Methods[0] != s.AuthTypeUsernamePassword {
		return
	}
	if s.WriteAuthResponse(c, s.AuthResponse{Method: s.AuthTypeUsernamePassword}) != nil {
		return
	}
	user, e := s.ReadUsernamePasswordAuthRequest(r)
	if e != nil || user.Username != "honey" || subtle.ConstantTimeCompare([]byte(user.Password), []byte(password)) != 1 {
		return
	}
	if s.WriteUsernamePasswordAuthResponse(c, s.UsernamePasswordAuthResponse{}) != nil {
		return
	}
	req, e := s.ReadRequest(r)
	if e != nil || req.Command != s.CommandConnect {
		return
	}
	if req.Destination.Fqdn == uot.MagicAddress {
		if s.WriteResponse(c, s.Response{}) == nil {
			relayUDP(c, r, stack, addresses)
		}
		return
	}
	ctx, cancel := context.WithTimeout(context.Background(), 8*time.Second)
	defer cancel()
	upstream, e := stack.DialContext(ctx, "tcp", req.Destination.String())
	if e != nil {
		s.WriteResponse(c, s.Response{ReplyCode: 4})
		return
	}
	defer upstream.Close()
	if s.WriteResponse(c, s.Response{}) != nil {
		return
	}
	c.SetDeadline(time.Time{})
	go func() {
		io.Copy(upstream, r)
		if w, ok := upstream.(interface{ CloseWrite() error }); ok {
			w.CloseWrite()
		} else {
			upstream.Close()
		}
	}()
	io.Copy(c, upstream)
}
func relayUDP(c net.Conn, r *bufio.Reader, stack *netstack.Net, addresses []netip.Addr) {
	req, e := uot.ReadRequest(r)
	if e != nil {
		return
	}
	sockets := map[bool]net.PacketConn{}
	var lock sync.Mutex
	for _, local := range addresses {
		u, err := stack.ListenUDPAddrPort(netip.AddrPortFrom(local, 0))
		if err != nil {
			return
		}
		sockets[local.Is4()] = u
		defer u.Close()
		go func() {
			defer c.Close()
			buf := make([]byte, 65535)
			for {
				n, from, err := u.ReadFrom(buf)
				if err != nil {
					return
				}
				lock.Lock()
				c.SetWriteDeadline(time.Now().Add(15 * time.Second))
				if !req.IsConnect {
					err = uot.AddrParser.WriteAddrPort(c, M.SocksaddrFromNet(from))
				}
				if err == nil {
					err = binary.Write(c, binary.BigEndian, uint16(n))
				}
				if err == nil {
					_, err = c.Write(buf[:n])
				}
				lock.Unlock()
				if err != nil {
					return
				}
			}
		}()
	}
	buf := make([]byte, 65535)
	for {
		c.SetReadDeadline(time.Now().Add(2 * time.Minute))
		target := req.Destination
		if !req.IsConnect {
			target, e = uot.AddrParser.ReadAddrPort(r)
			if e != nil {
				return
			}
		}
		var n uint16
		if binary.Read(r, binary.BigEndian, &n) != nil {
			return
		}
		if _, e = io.ReadFull(r, buf[:n]); e != nil {
			return
		}
		if target.IsDomain() {
			names, e := stack.LookupHost(target.Fqdn)
			if e != nil || len(names) == 0 {
				continue
			}
			target.Addr, e = netip.ParseAddr(names[0])
			if e != nil {
				continue
			}
		}
		u := sockets[target.Addr.Unmap().Is4()]
		if u == nil {
			continue
		}
		if _, e = u.WriteTo(buf[:n], target.UDPAddr()); e != nil {
			return
		}
	}
}
