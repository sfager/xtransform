<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:param name="n" select="5"/>
<xsl:template name="fact"><xsl:param name="x" select="1"/><xsl:param name="acc" select="1"/><xsl:choose><xsl:when test="$x &lt;= 1"><xsl:value-of select="$acc"/></xsl:when><xsl:otherwise><xsl:call-template name="fact"><xsl:with-param name="x" select="$x - 1"/><xsl:with-param name="acc" select="$acc * $x"/></xsl:call-template></xsl:otherwise></xsl:choose></xsl:template>
<xsl:template match="/"><xsl:call-template name="fact"><xsl:with-param name="x" select="$n"/></xsl:call-template>,<xsl:call-template name="fact"/>,<xsl:call-template name="fact"><xsl:with-param name="x" select="9"/></xsl:call-template></xsl:template>
</xsl:stylesheet>
